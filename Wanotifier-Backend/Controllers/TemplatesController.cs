using Microsoft.AspNetCore.Mvc;
using Wanotifier_Backend.Contracts;
using Wanotifier_Backend.Services;

namespace Wanotifier_Backend.Controllers;

/// <summary>Template Studio API.</summary>
[ApiController]
[Route("api/tenants/{tenantId:guid}/templates")]
public class TemplatesController : ControllerBase
{
    private readonly TemplateService _templates;

    public TemplatesController(TemplateService templates) => _templates = templates;

    /// <summary>List templates (from the local DB). Filter by account and/or status (APPROVED, PENDING, REJECTED...).</summary>
    [HttpGet]
    public Task<List<TemplateDto>> List(Guid tenantId, [FromQuery] Guid? whatsAppAccountId, [FromQuery] string? status, CancellationToken ct)
        => _templates.ListAsync(tenantId, whatsAppAccountId, status, ct);

    [HttpGet("{templateId:guid}")]
    public Task<TemplateDto> Get(Guid tenantId, Guid templateId, CancellationToken ct)
        => _templates.GetAsync(tenantId, templateId, ct);

    /// <summary>Validate the template and submit it to Meta for review.</summary>
    [HttpPost]
    public async Task<ActionResult<TemplateDto>> Create(Guid tenantId, CreateTemplateRequest req, CancellationToken ct)
    {
        var created = await _templates.CreateAsync(tenantId, req, ct);
        return CreatedAtAction(nameof(Get), new { tenantId, templateId = created.Id }, created);
    }

    /// <summary>Check a template against Meta's rules without submitting it (for live validation in the editor).</summary>
    [HttpPost("validate")]
    public ActionResult<object> Validate(Guid tenantId, CreateTemplateRequest req)
    {
        var errors = TemplatePayloadBuilder.Validate(req);
        return Ok(new { valid = errors.Count == 0, errors, payload = errors.Count == 0 ? TemplatePayloadBuilder.Build(req) : null });
    }

    /// <summary>Pull all templates from Meta for one WhatsApp account and update the local copy.</summary>
    [HttpPost("sync")]
    public Task<TemplateSyncResultDto> Sync(Guid tenantId, [FromQuery] Guid whatsAppAccountId, CancellationToken ct)
        => _templates.SyncAsync(tenantId, whatsAppAccountId, ct);

    /// <summary>Delete the template on Meta and locally.</summary>
    [HttpDelete("{templateId:guid}")]
    public async Task<IActionResult> Delete(Guid tenantId, Guid templateId, CancellationToken ct)
    {
        await _templates.DeleteAsync(tenantId, templateId, ct);
        return NoContent();
    }

    /// <summary>Send an approved template to a number, e.g. the owner's own WhatsApp.</summary>
    [HttpPost("{templateId:guid}/send-test")]
    public Task<SendMessageResultDto> SendTest(Guid tenantId, Guid templateId, SendTestTemplateRequest req, CancellationToken ct)
        => _templates.SendTestAsync(tenantId, templateId, req, ct);
}
