using System.Threading.Channels;

namespace Wanotifier_Backend.Webhooks;

/// <summary>
/// In-memory queue between the webhook endpoint and the background processor,
/// so the endpoint can answer Meta immediately (Meta retries slow or failed deliveries).
/// Events are also written to the WebhookEvents table first, so nothing is lost on restart.
/// </summary>
public class WebhookQueue
{
    private readonly Channel<long> _channel = Channel.CreateUnbounded<long>(
        new UnboundedChannelOptions { SingleReader = true });

    public ValueTask EnqueueAsync(long webhookEventId, CancellationToken ct = default)
        => _channel.Writer.WriteAsync(webhookEventId, ct);

    public IAsyncEnumerable<long> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}
