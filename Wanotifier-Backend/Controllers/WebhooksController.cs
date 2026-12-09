using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Wanotifier_Backend.Data;
using Wanotifier_Backend.Data.Entities;
using Wanotifier_Backend.Options;
using Wanotifier_Backend.Webhooks;

namespace Wanotifier_Backend.Controllers;

/// <summary>
/// Meta webhook endpoint. Keep the same URL in App Dashboard → WhatsApp → Configuration:
/// https://&lt;your-tunnel&gt;/webhooks
/// </summary>
[ApiController]
[Route("webhooks")]
public class WebhooksController : ControllerBase
{
    private readonly WhatsAppOptions _opts;
    private readonly AppDbContext _db;
    private readonly WebhookQueue _queue;
    private readonly ILogger<WebhooksController> _logger;

    public WebhooksController(IOptions<WhatsAppOptions> opts, AppDbContext db, WebhookQueue queue, ILogger<WebhooksController> logger)
    {
        _opts = opts.Value;
        _db = db;
        _queue = queue;
        _logger = logger;
    }

    /// <summary>Verification handshake Meta performs when you save the callback URL.</summary>
    [HttpGet]
    public IActionResult Verify(
        [FromQuery(Name = "hub.mode")] string? mode,
        [FromQuery(Name = "hub.verify_token")] string? verifyToken,
        [FromQuery(Name = "hub.challenge")] string? challenge)
    {
        if (mode == "subscribe" && !string.IsNullOrEmpty(_opts.WebhookVerifyToken) && verifyToken == _opts.WebhookVerifyToken)
        {
            _logger.LogInformation("Webhook verified by Meta");
            return Content(challenge ?? string.Empty, "text/plain");
        }

        _logger.LogWarning("Webhook verification failed (mode={Mode})", mode);
        return StatusCode(StatusCodes.Status403Forbidden);
    }

    /// <summary>Receives events. Validates the signature, stores the payload, queues it, returns 200 fast.</summary>
    [HttpPost]
    public async Task<IActionResult> Receive(CancellationToken ct)
    {
        using var ms = new MemoryStream();
        await Request.Body.CopyToAsync(ms, ct);
        var raw = ms.ToArray();

        if (_opts.ValidateWebhookSignature)
        {
            if (string.IsNullOrEmpty(_opts.AppSecret))
            {
                _logger.LogWarning("WhatsApp:AppSecret is not set, so webhook signatures cannot be checked. Set it in User Secrets.");
            }
            else if (!WebhookSignatureValidator.IsValid(raw, Request.Headers["X-Hub-Signature-256"], _opts.AppSecret))
            {
                _logger.LogWarning("Rejected webhook with invalid signature");
                return Unauthorized();
            }
        }

        var evt = new WebhookEvent { Payload = System.Text.Encoding.UTF8.GetString(raw) };
        _db.WebhookEvents.Add(evt);
        await _db.SaveChangesAsync(ct);
        await _queue.EnqueueAsync(evt.Id, ct);

        return Ok();
    }
}
