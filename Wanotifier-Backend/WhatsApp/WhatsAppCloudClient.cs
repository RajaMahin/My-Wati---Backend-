using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Wanotifier_Backend.Options;
using Wanotifier_Backend.WhatsApp.Models;

namespace Wanotifier_Backend.WhatsApp;

/// <summary>
/// Thin typed client over the WhatsApp Cloud API (Graph API).
/// Every call takes the access token of the WABA it acts on, so one client serves all tenants.
/// </summary>
public class WhatsAppCloudClient
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly WhatsAppOptions _opts;
    private readonly ILogger<WhatsAppCloudClient> _logger;

    public WhatsAppCloudClient(HttpClient http, IOptions<WhatsAppOptions> opts, ILogger<WhatsAppCloudClient> logger)
    {
        _http = http;
        _opts = opts.Value;
        _logger = logger;
    }

    private string Url(string path) => $"{_opts.GraphBaseUrl.TrimEnd('/')}/{_opts.GraphApiVersion}/{path.TrimStart('/')}";

    // ---------------------------------------------------------------- Onboarding

    /// <summary>Exchange the Embedded Signup code for a business integration token (server-side only).</summary>
    public async Task<TokenExchangeResponse> ExchangeCodeForTokenAsync(string code, CancellationToken ct = default)
    {
        var url = Url("oauth/access_token")
                  + $"?client_id={Uri.EscapeDataString(_opts.AppId)}"
                  + $"&client_secret={Uri.EscapeDataString(_opts.AppSecret)}"
                  + $"&code={Uri.EscapeDataString(code)}";
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        return await SendAsync<TokenExchangeResponse>(req, ct);
    }

    /// <summary>Subscribe this app to the WABA's webhooks (messages, template status, etc.).</summary>
    public Task<SuccessResponse> SubscribeAppToWabaAsync(string wabaId, string accessToken, CancellationToken ct = default)
        => PostJsonAsync<SuccessResponse>($"{wabaId}/subscribed_apps", accessToken, null, ct);

    /// <summary>Register a phone number for Cloud API use. The PIN becomes its two-step verification PIN.</summary>
    public Task<SuccessResponse> RegisterPhoneNumberAsync(string phoneNumberId, string pin, string accessToken, CancellationToken ct = default)
        => PostJsonAsync<SuccessResponse>($"{phoneNumberId}/register", accessToken,
            new { messaging_product = "whatsapp", pin }, ct);

    public Task<WabaInfo> GetWabaAsync(string wabaId, string accessToken, CancellationToken ct = default)
        => GetAsync<WabaInfo>($"{wabaId}?fields=id,name,currency,timezone_id", accessToken, ct);

    public Task<PhoneNumberInfo> GetPhoneNumberAsync(string phoneNumberId, string accessToken, CancellationToken ct = default)
        => GetAsync<PhoneNumberInfo>(
            $"{phoneNumberId}?fields=id,display_phone_number,verified_name,quality_rating,code_verification_status",
            accessToken, ct);

    public Task<GraphPaged<PhoneNumberInfo>> GetPhoneNumbersAsync(string wabaId, string accessToken, CancellationToken ct = default)
        => GetAsync<GraphPaged<PhoneNumberInfo>>(
            $"{wabaId}/phone_numbers?fields=id,display_phone_number,verified_name,quality_rating,code_verification_status",
            accessToken, ct);

    // ---------------------------------------------------------------- Templates

    public Task<CreateTemplateResponse> CreateTemplateAsync(string wabaId, JsonObject templatePayload, string accessToken, CancellationToken ct = default)
        => PostJsonAsync<CreateTemplateResponse>($"{wabaId}/message_templates", accessToken, templatePayload, ct);

    /// <summary>Fetch all templates of a WABA, following paging cursors.</summary>
    public async Task<List<TemplateInfo>> GetAllTemplatesAsync(string wabaId, string accessToken, CancellationToken ct = default)
    {
        var result = new List<TemplateInfo>();
        string? after = null;
        do
        {
            var path = $"{wabaId}/message_templates?fields=id,name,language,status,category,rejected_reason,quality_score,components&limit=100";
            if (after is not null) path += $"&after={Uri.EscapeDataString(after)}";
            var page = await GetAsync<GraphPaged<TemplateInfo>>(path, accessToken, ct);
            result.AddRange(page.Data);
            after = page.Paging?.Next is null ? null : page.Paging?.Cursors?.After;
        } while (after is not null);
        return result;
    }

    /// <summary>Delete a template by name (all languages) or, with hsmId, one specific template.</summary>
    public async Task<SuccessResponse> DeleteTemplateAsync(string wabaId, string name, string? hsmId, string accessToken, CancellationToken ct = default)
    {
        var path = $"{wabaId}/message_templates?name={Uri.EscapeDataString(name)}";
        if (!string.IsNullOrEmpty(hsmId)) path += $"&hsm_id={Uri.EscapeDataString(hsmId)}";
        using var req = new HttpRequestMessage(HttpMethod.Delete, Url(path));
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await SendAsync<SuccessResponse>(req, ct);
    }

    // ---------------------------------------------------------------- Messages

    /// <summary>Send an approved template. Components carry the variable values (may be null for templates without variables).</summary>
    public Task<SendMessageResponse> SendTemplateMessageAsync(
        string phoneNumberId, string to, string templateName, string language, JsonArray? components,
        string accessToken, CancellationToken ct = default)
    {
        var template = new JsonObject
        {
            ["name"] = templateName,
            ["language"] = new JsonObject { ["code"] = language }
        };
        if (components is { Count: > 0 }) template["components"] = components;

        var body = new JsonObject
        {
            ["messaging_product"] = "whatsapp",
            ["recipient_type"] = "individual",
            ["to"] = to,
            ["type"] = "template",
            ["template"] = template
        };
        return PostJsonAsync<SendMessageResponse>($"{phoneNumberId}/messages", accessToken, body, ct);
    }

    /// <summary>Send free-form text. Only works inside the 24-hour customer service window.</summary>
    public Task<SendMessageResponse> SendTextMessageAsync(string phoneNumberId, string to, string text, string accessToken, CancellationToken ct = default)
        => PostJsonAsync<SendMessageResponse>($"{phoneNumberId}/messages", accessToken, new
        {
            messaging_product = "whatsapp",
            recipient_type = "individual",
            to,
            type = "text",
            text = new { preview_url = false, body = text }
        }, ct);

    // ---------------------------------------------------------------- Plumbing

    private async Task<T> GetAsync<T>(string path, string accessToken, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, Url(path));
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return await SendAsync<T>(req, ct);
    }

    private async Task<T> PostJsonAsync<T>(string path, string accessToken, object? body, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, Url(path));
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        if (body is not null)
        {
            var json = body is JsonNode node ? node.ToJsonString() : JsonSerializer.Serialize(body, JsonOpts);
            req.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }
        return await SendAsync<T>(req, ct);
    }

    private async Task<T> SendAsync<T>(HttpRequestMessage req, CancellationToken ct)
    {
        using var res = await _http.SendAsync(req, ct);
        var raw = await res.Content.ReadAsStringAsync(ct);

        if (!res.IsSuccessStatusCode)
        {
            GraphError? error = null;
            try { error = JsonSerializer.Deserialize<GraphErrorEnvelope>(raw, JsonOpts)?.Error; } catch (JsonException) { }
            // Log the path only: query strings can contain the app secret or codes.
            _logger.LogWarning("Graph API {Method} {Path} failed: {Status} {Code} {Message} (trace {Trace})",
                req.Method, req.RequestUri?.AbsolutePath, (int)res.StatusCode, error?.Code, error?.Message, error?.FbTraceId);
            throw new WhatsAppApiException(res.StatusCode, error, raw);
        }

        return JsonSerializer.Deserialize<T>(raw, JsonOpts)
               ?? throw new InvalidOperationException($"Empty response from Graph API for {req.RequestUri?.AbsolutePath}.");
    }
}
