using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Wanotifier_Backend.Contracts;
using Wanotifier_Backend.Data;
using Wanotifier_Backend.Data.Entities;
using Wanotifier_Backend.WhatsApp;

namespace Wanotifier_Backend.Services;

public partial class TemplateService
{
    private readonly AppDbContext _db;
    private readonly AccountResolver _accounts;
    private readonly WhatsAppCloudClient _wa;
    private readonly ILogger<TemplateService> _logger;

    [GeneratedRegex(@"\{\{\s*\d+\s*\}\}")] private static partial Regex VarRegex();

    public TemplateService(AppDbContext db, AccountResolver accounts, WhatsAppCloudClient wa, ILogger<TemplateService> logger)
    {
        _db = db;
        _accounts = accounts;
        _wa = wa;
        _logger = logger;
    }

    public async Task<List<TemplateDto>> ListAsync(Guid tenantId, Guid? whatsAppAccountId, string? status, CancellationToken ct)
    {
        var q = _db.MessageTemplates.AsNoTracking()
            .Where(t => t.WhatsAppAccount!.TenantId == tenantId);
        if (whatsAppAccountId is not null) q = q.Where(t => t.WhatsAppAccountId == whatsAppAccountId);
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(t => t.Status == status.ToUpper());

        var list = await q.OrderByDescending(t => t.UpdatedAtUtc).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    public async Task<TemplateDto> GetAsync(Guid tenantId, Guid templateId, CancellationToken ct)
        => ToDto(await LoadAsync(tenantId, templateId, ct));

    /// <summary>Validate, submit to Meta for review, and store locally with the returned status.</summary>
    public async Task<TemplateDto> CreateAsync(Guid tenantId, CreateTemplateRequest request, CancellationToken ct)
    {
        var errors = TemplatePayloadBuilder.Validate(request);
        if (errors.Count > 0) throw new ValidationFailedException(errors);

        var (account, token) = await _accounts.GetAsync(tenantId, request.WhatsAppAccountId, ct);

        var exists = await _db.MessageTemplates.AnyAsync(t =>
            t.WhatsAppAccountId == account.Id && t.Name == request.Name && t.Language == request.Language, ct);
        if (exists) throw new ValidationFailedException($"A template named '{request.Name}' ({request.Language}) already exists on this account.");

        var payload = TemplatePayloadBuilder.Build(request);
        var created = await _wa.CreateTemplateAsync(account.WabaId, payload, token, ct);

        var entity = new MessageTemplate
        {
            WhatsAppAccountId = account.Id,
            MetaTemplateId = created.Id,
            Name = request.Name,
            Language = request.Language,
            Category = string.IsNullOrEmpty(created.Category) ? request.Category.ToUpperInvariant() : created.Category,
            Status = string.IsNullOrEmpty(created.Status) ? "PENDING" : created.Status,
            ComponentsJson = payload["components"]!.ToJsonString()
        };
        _db.MessageTemplates.Add(entity);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Template {Name} submitted for WABA {Waba}: {Status}", entity.Name, account.WabaId, entity.Status);
        return ToDto(entity);
    }

    /// <summary>Pull every template from Meta and make the local copy match (add, update, remove).</summary>
    public async Task<TemplateSyncResultDto> SyncAsync(Guid tenantId, Guid whatsAppAccountId, CancellationToken ct)
    {
        var (account, token) = await _accounts.GetAsync(tenantId, whatsAppAccountId, ct);
        var remote = await _wa.GetAllTemplatesAsync(account.WabaId, token, ct);
        var local = await _db.MessageTemplates.Where(t => t.WhatsAppAccountId == account.Id).ToListAsync(ct);

        int added = 0, updated = 0;
        foreach (var r in remote)
        {
            var match = local.FirstOrDefault(l => l.MetaTemplateId == r.Id)
                        ?? local.FirstOrDefault(l => l.Name == r.Name && l.Language == r.Language);
            if (match is null)
            {
                match = new MessageTemplate { WhatsAppAccountId = account.Id };
                _db.MessageTemplates.Add(match);
                local.Add(match);
                added++;
            }
            else updated++;

            match.MetaTemplateId = r.Id;
            match.Name = r.Name;
            match.Language = r.Language;
            match.Category = r.Category;
            match.Status = r.Status;
            match.RejectedReason = string.IsNullOrEmpty(r.RejectedReason) || r.RejectedReason == "NONE" ? null : r.RejectedReason;
            match.QualityScore = ReadQualityScore(r.QualityScore);
            match.ComponentsJson = r.Components.ValueKind == JsonValueKind.Undefined ? "[]" : r.Components.GetRawText();
            match.UpdatedAtUtc = DateTime.UtcNow;
        }

        var remoteIds = remote.Select(r => r.Id).ToHashSet();
        var removed = local.Where(l => l.MetaTemplateId is not null && !remoteIds.Contains(l.MetaTemplateId)).ToList();
        _db.MessageTemplates.RemoveRange(removed);

        await _db.SaveChangesAsync(ct);
        return new TemplateSyncResultDto(added, updated, removed.Count, remote.Count);
    }

    public async Task DeleteAsync(Guid tenantId, Guid templateId, CancellationToken ct)
    {
        var template = await LoadAsync(tenantId, templateId, ct);
        var (account, token) = await _accounts.GetAsync(tenantId, template.WhatsAppAccountId, ct);

        try
        {
            await _wa.DeleteTemplateAsync(account.WabaId, template.Name, template.MetaTemplateId, token, ct);
        }
        catch (WhatsAppApiException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.LogInformation("Template {Name} was already gone on Meta; removing locally.", template.Name);
        }

        _db.MessageTemplates.Remove(template);
        await _db.SaveChangesAsync(ct);
    }

    /// <summary>Send an APPROVED template to a number (e.g. the owner's own WhatsApp) to see how it looks.</summary>
    public async Task<SendMessageResultDto> SendTestAsync(Guid tenantId, Guid templateId, SendTestTemplateRequest req, CancellationToken ct)
    {
        var template = await LoadAsync(tenantId, templateId, ct);
        if (!string.Equals(template.Status, "APPROVED", StringComparison.OrdinalIgnoreCase))
            throw new ValidationFailedException($"Only APPROVED templates can be sent. This one is {template.Status}.");

        var (account, token) = await _accounts.GetAsync(tenantId, template.WhatsAppAccountId, ct);
        var from = req.FromPhoneNumberId is null
            ? account.PhoneNumbers.OrderByDescending(p => p.IsRegistered).FirstOrDefault()
            : account.PhoneNumbers.FirstOrDefault(p => p.Id == req.FromPhoneNumberId);
        if (from is null) throw new ValidationFailedException("This WhatsApp account has no phone number to send from.");

        var components = BuildSendComponents(template.ComponentsJson, req);
        var res = await _wa.SendTemplateMessageAsync(from.PhoneNumberId, NormalizeRecipient(req.To),
            template.Name, template.Language, components, token, ct);

        var msg = res.Messages.FirstOrDefault();
        return new SendMessageResultDto(msg?.Id, res.Contacts.FirstOrDefault()?.WaId, msg?.MessageStatus);
    }

    /// <summary>Applies a message_template_status_update webhook. Returns false if the template is unknown locally.</summary>
    public async Task<bool> ApplyStatusUpdateAsync(string metaTemplateId, string? name, string? language,
        string newStatus, string? reason, CancellationToken ct)
    {
        var template = await _db.MessageTemplates.FirstOrDefaultAsync(t => t.MetaTemplateId == metaTemplateId, ct);
        if (template is null && name is not null)
            template = await _db.MessageTemplates.FirstOrDefaultAsync(t => t.Name == name && t.Language == language, ct);
        if (template is null) return false;

        template.Status = newStatus.ToUpperInvariant();
        template.RejectedReason = string.IsNullOrEmpty(reason) || reason == "NONE" ? null : reason;
        template.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> ApplyCategoryUpdateAsync(string metaTemplateId, string newCategory, CancellationToken ct)
    {
        var template = await _db.MessageTemplates.FirstOrDefaultAsync(t => t.MetaTemplateId == metaTemplateId, ct);
        if (template is null) return false;
        template.Category = newCategory.ToUpperInvariant();
        template.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> ApplyQualityUpdateAsync(string metaTemplateId, string newScore, CancellationToken ct)
    {
        var template = await _db.MessageTemplates.FirstOrDefaultAsync(t => t.MetaTemplateId == metaTemplateId, ct);
        if (template is null) return false;
        template.QualityScore = newScore;
        template.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return true;
    }

    // ------------------------------------------------------------------ helpers

    private async Task<MessageTemplate> LoadAsync(Guid tenantId, Guid templateId, CancellationToken ct)
        => await _db.MessageTemplates.FirstOrDefaultAsync(t => t.Id == templateId && t.WhatsAppAccount!.TenantId == tenantId, ct)
           ?? throw new NotFoundException($"Template {templateId} not found.");

    private static string NormalizeRecipient(string to) => new(to.Where(char.IsDigit).ToArray());

    private static string? ReadQualityScore(JsonElement? q)
    {
        if (q is null || q.Value.ValueKind != JsonValueKind.Object) return null;
        return q.Value.TryGetProperty("score", out var s) ? s.GetString() : null;
    }

    /// <summary>Turns stored template components + supplied values into the send-time "components" array.</summary>
    private static JsonArray BuildSendComponents(string componentsJson, SendTestTemplateRequest req)
    {
        var result = new JsonArray();
        var components = JsonNode.Parse(componentsJson) as JsonArray ?? new JsonArray();

        foreach (var c in components)
        {
            var type = c?["type"]?.GetValue<string>()?.ToUpperInvariant();
            switch (type)
            {
                case "HEADER":
                {
                    var format = c!["format"]?.GetValue<string>()?.ToUpperInvariant();
                    if (format == "TEXT" && VarRegex().IsMatch(c["text"]?.GetValue<string>() ?? ""))
                    {
                        Require(req.HeaderTextParameter, "HeaderTextParameter");
                        result.Add(new JsonObject
                        {
                            ["type"] = "header",
                            ["parameters"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = req.HeaderTextParameter })
                        });
                    }
                    else if (format is "IMAGE" or "VIDEO" or "DOCUMENT")
                    {
                        Require(req.HeaderMediaUrl, "HeaderMediaUrl");
                        var key = format.ToLowerInvariant();
                        result.Add(new JsonObject
                        {
                            ["type"] = "header",
                            ["parameters"] = new JsonArray(new JsonObject
                            {
                                ["type"] = key,
                                [key] = new JsonObject { ["link"] = req.HeaderMediaUrl }
                            })
                        });
                    }
                    break;
                }
                case "BODY":
                {
                    var count = VarRegex().Matches(c!["text"]?.GetValue<string>() ?? "")
                        .Select(m => m.Value).Distinct().Count();
                    if (count == 0) break;
                    if (req.BodyParameters.Count != count)
                        throw new ValidationFailedException($"This template's body needs {count} parameter(s); got {req.BodyParameters.Count}.");
                    var parameters = new JsonArray();
                    foreach (var p in req.BodyParameters)
                        parameters.Add(new JsonObject { ["type"] = "text", ["text"] = p });
                    result.Add(new JsonObject { ["type"] = "body", ["parameters"] = parameters });
                    break;
                }
                case "BUTTONS":
                {
                    var buttons = c!["buttons"] as JsonArray ?? new JsonArray();
                    for (var i = 0; i < buttons.Count; i++)
                    {
                        var b = buttons[i];
                        if (b?["type"]?.GetValue<string>()?.ToUpperInvariant() == "URL"
                            && VarRegex().IsMatch(b["url"]?.GetValue<string>() ?? ""))
                        {
                            Require(req.UrlButtonParameter, "UrlButtonParameter");
                            result.Add(new JsonObject
                            {
                                ["type"] = "button",
                                ["sub_type"] = "url",
                                ["index"] = i.ToString(),
                                ["parameters"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = req.UrlButtonParameter })
                            });
                        }
                    }
                    break;
                }
            }
        }
        return result;
    }

    private static void Require(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ValidationFailedException($"{field} is required for this template.");
    }

    private static TemplateDto ToDto(MessageTemplate t)
    {
        object components;
        try { components = JsonSerializer.Deserialize<JsonElement>(t.ComponentsJson); }
        catch (JsonException) { components = Array.Empty<object>(); }

        return new TemplateDto(t.Id, t.WhatsAppAccountId, t.MetaTemplateId, t.Name, t.Language, t.Category,
            t.Status, t.RejectedReason, t.QualityScore, components, t.CreatedAtUtc, t.UpdatedAtUtc);
    }
}
