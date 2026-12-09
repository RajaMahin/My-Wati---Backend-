using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Wanotifier_Backend.Data;
using Wanotifier_Backend.Services;

namespace Wanotifier_Backend.Webhooks;

/// <summary>
/// Background worker that processes stored webhook events.
/// Handles template status/category/quality updates now; message and status events are logged
/// and are the hook point for the inbox, delivery reports, bulk and scheduled messaging later.
/// </summary>
public class WebhookProcessor : BackgroundService
{
    private readonly WebhookQueue _queue;
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<WebhookProcessor> _logger;

    public WebhookProcessor(WebhookQueue queue, IServiceScopeFactory scopes, ILogger<WebhookProcessor> logger)
    {
        _queue = queue;
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeueUnprocessedAsync(stoppingToken);

        await foreach (var id in _queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessAsync(id, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process webhook event {Id}", id);
            }
        }
    }

    /// <summary>On startup, pick up events that were stored but not processed (e.g. app was stopped).</summary>
    private async Task RequeueUnprocessedAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var pending = await db.WebhookEvents.Where(e => !e.Processed && e.Error == null)
                .OrderBy(e => e.Id).Select(e => e.Id).Take(1000).ToListAsync(ct);
            foreach (var id in pending) await _queue.EnqueueAsync(id, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not requeue unprocessed webhook events");
        }
    }

    private async Task ProcessAsync(long id, CancellationToken ct)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var templates = scope.ServiceProvider.GetRequiredService<TemplateService>();

        var evt = await db.WebhookEvents.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (evt is null || evt.Processed) return;

        try
        {
            using var doc = JsonDocument.Parse(evt.Payload);
            var root = doc.RootElement;

            if (!root.TryGetProperty("entry", out var entries) || entries.ValueKind != JsonValueKind.Array)
            {
                evt.Processed = true;
                await db.SaveChangesAsync(ct);
                return;
            }

            foreach (var entry in entries.EnumerateArray())
            {
                var wabaId = entry.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                evt.WabaId ??= wabaId;

                if (!entry.TryGetProperty("changes", out var changes)) continue;
                foreach (var change in changes.EnumerateArray())
                {
                    var field = change.GetProperty("field").GetString();
                    evt.Field ??= field;
                    var value = change.GetProperty("value");
                    await HandleChangeAsync(field, value, wabaId, templates, ct);
                }
            }

            evt.Processed = true;
        }
        catch (Exception ex)
        {
            evt.Error = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
            _logger.LogError(ex, "Error processing webhook event {Id}", id);
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task HandleChangeAsync(string? field, JsonElement value, string? wabaId, TemplateService templates, CancellationToken ct)
    {
        switch (field)
        {
            case "message_template_status_update":
            {
                var templateId = ReadId(value, "message_template_id");
                var status = Str(value, "event") ?? "UNKNOWN";
                var found = templateId is not null && await templates.ApplyStatusUpdateAsync(
                    templateId, Str(value, "message_template_name"), Str(value, "message_template_language"),
                    status, Str(value, "reason"), ct);
                _logger.LogInformation("Template {Name} ({Id}) on WABA {Waba} → {Status} {Reason} (known locally: {Found})",
                    Str(value, "message_template_name"), templateId, wabaId, status, Str(value, "reason"), found);
                break;
            }
            case "template_category_update":
            {
                var templateId = ReadId(value, "message_template_id");
                var newCategory = Str(value, "new_category");
                if (templateId is not null && newCategory is not null)
                    await templates.ApplyCategoryUpdateAsync(templateId, newCategory, ct);
                _logger.LogInformation("Template {Id} category → {Category}", templateId, newCategory);
                break;
            }
            case "message_template_quality_update":
            {
                var templateId = ReadId(value, "message_template_id");
                var newScore = Str(value, "new_quality_score");
                if (templateId is not null && newScore is not null)
                    await templates.ApplyQualityUpdateAsync(templateId, newScore, ct);
                _logger.LogInformation("Template {Id} quality → {Score}", templateId, newScore);
                break;
            }
            case "messages":
            {
                // Incoming messages and delivery statuses. Stored raw in WebhookEvents for now.
                if (value.TryGetProperty("messages", out var msgs))
                    foreach (var m in msgs.EnumerateArray())
                        _logger.LogInformation("Incoming {Type} message from {From} on WABA {Waba}",
                            Str(m, "type"), Str(m, "from"), wabaId);
                if (value.TryGetProperty("statuses", out var statuses))
                    foreach (var s in statuses.EnumerateArray())
                        _logger.LogInformation("Message {Id} → {Status} for {Recipient}",
                            Str(s, "id"), Str(s, "status"), Str(s, "recipient_id"));
                break;
            }
            default:
                _logger.LogInformation("Webhook field {Field} received for WABA {Waba} (not handled yet)", field, wabaId);
                break;
        }
    }

    private static string? Str(JsonElement el, string name)
        => el.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>Template IDs arrive as numbers in webhooks; read them as strings.</summary>
    private static string? ReadId(JsonElement el, string name)
    {
        if (!el.TryGetProperty(name, out var v)) return null;
        return v.ValueKind switch
        {
            JsonValueKind.Number => v.GetRawText(),
            JsonValueKind.String => v.GetString(),
            _ => null
        };
    }
}
