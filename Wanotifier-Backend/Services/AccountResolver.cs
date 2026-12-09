using Microsoft.EntityFrameworkCore;
using Wanotifier_Backend.Data;
using Wanotifier_Backend.Data.Entities;

namespace Wanotifier_Backend.Services;

/// <summary>Loads a tenant's WhatsApp account and decrypts its token, enforcing tenant ownership.</summary>
public class AccountResolver
{
    private readonly AppDbContext _db;
    private readonly ISecretProtector _protector;

    public AccountResolver(AppDbContext db, ISecretProtector protector)
    {
        _db = db;
        _protector = protector;
    }

    public async Task<(WhatsAppAccount Account, string AccessToken)> GetAsync(
        Guid tenantId, Guid whatsAppAccountId, CancellationToken ct = default)
    {
        var account = await _db.WhatsAppAccounts
            .Include(a => a.PhoneNumbers)
            .FirstOrDefaultAsync(a => a.Id == whatsAppAccountId && a.TenantId == tenantId, ct)
            ?? throw new NotFoundException($"WhatsApp account {whatsAppAccountId} not found for this tenant.");

        return (account, _protector.Unprotect(account.AccessTokenProtected));
    }
}
