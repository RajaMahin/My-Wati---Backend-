using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Wanotifier_Backend.Contracts;
using Wanotifier_Backend.Data;
using Wanotifier_Backend.Data.Entities;
using Wanotifier_Backend.Options;
using Wanotifier_Backend.WhatsApp;

namespace Wanotifier_Backend.Services;

/// <summary>
/// Connects a business's WhatsApp account to the CRM.
/// Embedded Signup: code exchange → subscribe webhooks → register number → save.
/// Dev: attaches your own test WABA from configuration.
/// </summary>
public class OnboardingService
{
    private readonly AppDbContext _db;
    private readonly WhatsAppCloudClient _wa;
    private readonly ISecretProtector _protector;
    private readonly WhatsAppOptions _opts;
    private readonly ILogger<OnboardingService> _logger;

    public OnboardingService(AppDbContext db, WhatsAppCloudClient wa, ISecretProtector protector,
        IOptions<WhatsAppOptions> opts, ILogger<OnboardingService> logger)
    {
        _db = db;
        _wa = wa;
        _protector = protector;
        _opts = opts.Value;
        _logger = logger;
    }

    public EmbeddedSignupConfigDto GetEmbeddedSignupConfig()
    {
        if (string.IsNullOrWhiteSpace(_opts.AppId) || string.IsNullOrWhiteSpace(_opts.EmbeddedSignupConfigId))
            throw new ValidationFailedException("WhatsApp:AppId and WhatsApp:EmbeddedSignupConfigId must be configured.");
        return new EmbeddedSignupConfigDto(_opts.AppId, _opts.EmbeddedSignupConfigId, _opts.GraphApiVersion);
    }

    public async Task<OnboardingResultDto> CompleteEmbeddedSignupAsync(CompleteEmbeddedSignupRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_opts.AppId) || string.IsNullOrWhiteSpace(_opts.AppSecret))
            throw new ValidationFailedException("WhatsApp:AppId and WhatsApp:AppSecret must be configured for Embedded Signup.");

        var steps = new List<OnboardingStepResult>();

        // 1. Exchange the code (valid for a short time, single use). Nothing works without this.
        var tokenResponse = await _wa.ExchangeCodeForTokenAsync(req.Code, ct);
        var token = tokenResponse.AccessToken;
        steps.Add(new("exchange_code", true));

        // 2. Save tenant + account straight away so the token is never lost if a later step fails.
        var tenant = await GetOrCreateTenantAsync(req.TenantId, req.TenantName, ct);
        var account = await UpsertAccountAsync(tenant, req.WabaId, token, OnboardingSource.EmbeddedSignup, ct);

        try
        {
            var waba = await _wa.GetWabaAsync(req.WabaId, token, ct);
            account.Name = waba.Name;
        }
        catch (WhatsAppApiException ex)
        {
            _logger.LogWarning(ex, "Could not read WABA {Waba} details", req.WabaId);
        }

        // 3. Subscribe our app to this WABA's webhooks.
        steps.Add(await RunStepAsync("subscribe_webhooks", async () =>
        {
            await _wa.SubscribeAppToWabaAsync(req.WabaId, token, ct);
            account.WebhooksSubscribed = true;
        }));

        // 4. Register the number (skip for coexistence: those numbers are already registered).
        var phone = await UpsertPhoneAsync(account, req.PhoneNumberId, ct);
        if (req.IsCoexistence)
        {
            phone.IsRegistered = true;
            steps.Add(new("register_phone", true, "Skipped: coexistence number is already registered."));
        }
        else
        {
            steps.Add(await RunStepAsync("register_phone", async () =>
            {
                var pin = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
                await _wa.RegisterPhoneNumberAsync(req.PhoneNumberId, pin, token, ct);
                phone.IsRegistered = true;
                phone.PinProtected = _protector.Protect(pin);
            }));
        }

        // 5. Pull display number / verified name.
        steps.Add(await RunStepAsync("fetch_phone_details", async () =>
        {
            var info = await _wa.GetPhoneNumberAsync(req.PhoneNumberId, token, ct);
            phone.DisplayPhoneNumber = info.DisplayPhoneNumber;
            phone.VerifiedName = info.VerifiedName;
            phone.QualityRating = info.QualityRating;
        }));

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Embedded Signup completed for tenant {Tenant}, WABA {Waba}", tenant.Id, req.WabaId);

        return new OnboardingResultDto(tenant.Id, account.Id, account.WabaId, steps);
    }

    /// <summary>Attach the test WABA from appsettings/User Secrets to a tenant, for local development.</summary>
    public async Task<OnboardingResultDto> ConnectDevAccountAsync(ConnectDevAccountRequest req, CancellationToken ct)
    {
        var dev = _opts.DevAccount;
        if (string.IsNullOrWhiteSpace(dev.WabaId) || string.IsNullOrWhiteSpace(dev.AccessToken))
            throw new ValidationFailedException("Set WhatsApp:DevAccount:WabaId and WhatsApp:DevAccount:AccessToken (User Secrets) first.");

        var steps = new List<OnboardingStepResult>();
        var tenant = await GetOrCreateTenantAsync(req.TenantId, req.TenantName, ct);
        var account = await UpsertAccountAsync(tenant, dev.WabaId, dev.AccessToken, OnboardingSource.DevTestAccount, ct);

        steps.Add(await RunStepAsync("read_waba", async () =>
        {
            var waba = await _wa.GetWabaAsync(dev.WabaId, dev.AccessToken, ct);
            account.Name = waba.Name;
        }));

        steps.Add(await RunStepAsync("subscribe_webhooks", async () =>
        {
            await _wa.SubscribeAppToWabaAsync(dev.WabaId, dev.AccessToken, ct);
            account.WebhooksSubscribed = true;
        }));

        steps.Add(await RunStepAsync("fetch_phone_numbers", async () =>
        {
            var numbers = await _wa.GetPhoneNumbersAsync(dev.WabaId, dev.AccessToken, ct);
            foreach (var n in numbers.Data)
            {
                var phone = await UpsertPhoneAsync(account, n.Id, ct);
                phone.DisplayPhoneNumber = n.DisplayPhoneNumber;
                phone.VerifiedName = n.VerifiedName;
                phone.QualityRating = n.QualityRating;
                phone.IsRegistered = true; // the API Setup test number comes registered
            }
        }));

        await _db.SaveChangesAsync(ct);
        return new OnboardingResultDto(tenant.Id, account.Id, account.WabaId, steps);
    }

    // ------------------------------------------------------------------ helpers

    private async Task<OnboardingStepResult> RunStepAsync(string name, Func<Task> action)
    {
        try
        {
            await action();
            return new OnboardingStepResult(name, true);
        }
        catch (WhatsAppApiException ex)
        {
            _logger.LogWarning(ex, "Onboarding step {Step} failed", name);
            return new OnboardingStepResult(name, false, ex.Message);
        }
    }

    private async Task<Tenant> GetOrCreateTenantAsync(Guid? tenantId, string? tenantName, CancellationToken ct)
    {
        if (tenantId is not null)
            return await _db.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, ct)
                   ?? throw new NotFoundException($"Tenant {tenantId} not found.");

        if (string.IsNullOrWhiteSpace(tenantName))
            throw new ValidationFailedException("Give either TenantId or TenantName.");

        var tenant = new Tenant { Name = tenantName.Trim() };
        _db.Tenants.Add(tenant);
        await _db.SaveChangesAsync(ct);
        return tenant;
    }

    private async Task<WhatsAppAccount> UpsertAccountAsync(Tenant tenant, string wabaId, string token, OnboardingSource source, CancellationToken ct)
    {
        var account = await _db.WhatsAppAccounts.Include(a => a.PhoneNumbers)
            .FirstOrDefaultAsync(a => a.WabaId == wabaId, ct);

        if (account is not null && account.TenantId != tenant.Id)
            throw new ValidationFailedException("This WhatsApp account is already connected to another tenant.");

        if (account is null)
        {
            account = new WhatsAppAccount { TenantId = tenant.Id, WabaId = wabaId, Source = source };
            _db.WhatsAppAccounts.Add(account);
        }

        account.AccessTokenProtected = _protector.Protect(token);
        await _db.SaveChangesAsync(ct);
        return account;
    }

    private async Task<PhoneNumber> UpsertPhoneAsync(WhatsAppAccount account, string phoneNumberId, CancellationToken ct)
    {
        var phone = account.PhoneNumbers.FirstOrDefault(p => p.PhoneNumberId == phoneNumberId)
                    ?? await _db.PhoneNumbers.FirstOrDefaultAsync(p => p.PhoneNumberId == phoneNumberId, ct);

        if (phone is not null && phone.WhatsAppAccountId != account.Id)
            throw new ValidationFailedException("This phone number is already connected to another WhatsApp account.");

        if (phone is null)
        {
            phone = new PhoneNumber { WhatsAppAccountId = account.Id, PhoneNumberId = phoneNumberId };
            _db.PhoneNumbers.Add(phone);
            account.PhoneNumbers.Add(phone);
        }
        return phone;
    }
}
