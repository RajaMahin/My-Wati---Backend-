using System.Net.Http.Json;
using System.Text.Json;
using Wanotifier_Web.Models;

namespace Wanotifier_Web.Services;

/// <summary>
/// Result of one call to the backend. On failure, Error/Errors/MetaError come from the
/// ProblemDetails body the backend returns, so the page can show exactly what went wrong.
/// </summary>
public class ApiResult<T>
{
    public bool Ok { get; init; }
    public int Status { get; init; }
    public T? Data { get; init; }
    public string? Error { get; init; }
    public List<string> Errors { get; init; } = new();
    public string? MetaError { get; init; }
    public string? RawBody { get; init; }
}

/// <summary>Typed client for Wanotifier-Backend. Base URL comes from "Backend:BaseUrl" in appsettings.</summary>
public class BackendApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _http;

    public BackendApi(HttpClient http) => _http = http;

    // ---------------------------------------------------------------- Tenants
    public Task<ApiResult<List<TenantDto>>> GetTenantsAsync()
        => SendAsync<List<TenantDto>>(HttpMethod.Get, "api/tenants");

    public Task<ApiResult<TenantDto>> GetTenantAsync(Guid tenantId)
        => SendAsync<TenantDto>(HttpMethod.Get, $"api/tenants/{tenantId}");

    public Task<ApiResult<TenantDto>> CreateTenantAsync(string name)
        => SendAsync<TenantDto>(HttpMethod.Post, "api/tenants", new CreateTenantRequest(name));

    // ---------------------------------------------------------------- Onboarding
    public Task<ApiResult<OnboardingResultDto>> ConnectDevAccountAsync(ConnectDevAccountRequest req)
        => SendAsync<OnboardingResultDto>(HttpMethod.Post, "api/onboarding/dev/connect-test-account", req);

    // ---------------------------------------------------------------- Templates
    public Task<ApiResult<List<TemplateDto>>> GetTemplatesAsync(Guid tenantId, Guid? accountId, string? status)
    {
        var query = new List<string>();
        if (accountId is not null) query.Add($"whatsAppAccountId={accountId}");
        if (!string.IsNullOrWhiteSpace(status)) query.Add($"status={Uri.EscapeDataString(status)}");
        var qs = query.Count > 0 ? "?" + string.Join("&", query) : "";
        return SendAsync<List<TemplateDto>>(HttpMethod.Get, $"api/tenants/{tenantId}/templates{qs}");
    }

    public Task<ApiResult<TemplateDto>> GetTemplateAsync(Guid tenantId, Guid templateId)
        => SendAsync<TemplateDto>(HttpMethod.Get, $"api/tenants/{tenantId}/templates/{templateId}");

    public Task<ApiResult<TemplateValidationResultDto>> ValidateTemplateAsync(Guid tenantId, CreateTemplateRequest req)
        => SendAsync<TemplateValidationResultDto>(HttpMethod.Post, $"api/tenants/{tenantId}/templates/validate", req);

    public Task<ApiResult<TemplateDto>> CreateTemplateAsync(Guid tenantId, CreateTemplateRequest req)
        => SendAsync<TemplateDto>(HttpMethod.Post, $"api/tenants/{tenantId}/templates", req);

    public Task<ApiResult<TemplateSyncResultDto>> SyncTemplatesAsync(Guid tenantId, Guid accountId)
        => SendAsync<TemplateSyncResultDto>(HttpMethod.Post, $"api/tenants/{tenantId}/templates/sync?whatsAppAccountId={accountId}");

    public Task<ApiResult<object>> DeleteTemplateAsync(Guid tenantId, Guid templateId)
        => SendAsync<object>(HttpMethod.Delete, $"api/tenants/{tenantId}/templates/{templateId}");

    public Task<ApiResult<SendMessageResultDto>> SendTestTemplateAsync(Guid tenantId, Guid templateId, SendTestTemplateRequest req)
        => SendAsync<SendMessageResultDto>(HttpMethod.Post, $"api/tenants/{tenantId}/templates/{templateId}/send-test", req);

    // ---------------------------------------------------------------- Messages
    public Task<ApiResult<SendMessageResultDto>> SendTextAsync(Guid tenantId, SendTextRequest req)
        => SendAsync<SendMessageResultDto>(HttpMethod.Post, $"api/tenants/{tenantId}/messages/text", req);

    // ---------------------------------------------------------------- Plumbing
    private async Task<ApiResult<T>> SendAsync<T>(HttpMethod method, string url, object? body = null)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request);
        }
        catch (HttpRequestException ex)
        {
            return new ApiResult<T>
            {
                Ok = false,
                Error = $"Could not reach the backend at {_http.BaseAddress}. Is Wanotifier-Backend running? ({ex.Message})"
            };
        }

        using (response)
        {
            var raw = await response.Content.ReadAsStringAsync();
            var status = (int)response.StatusCode;

            if (response.IsSuccessStatusCode)
            {
                T? data = default;
                if (!string.IsNullOrWhiteSpace(raw)) data = JsonSerializer.Deserialize<T>(raw, Json);
                return new ApiResult<T> { Ok = true, Status = status, Data = data, RawBody = raw };
            }

            return ParseProblem<T>(status, raw);
        }
    }

    /// <summary>Reads the backend's ProblemDetails: title/detail, "errors" (list or field dictionary) and "metaError".</summary>
    private static ApiResult<T> ParseProblem<T>(int status, string raw)
    {
        string? error = null, metaError = null;
        var errors = new List<string>();

        try
        {
            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            var title = root.TryGetProperty("title", out var t) ? t.GetString() : null;
            var detail = root.TryGetProperty("detail", out var d) ? d.GetString() : null;
            // The backend's detail often repeats the title ("Validation failed: ..."), so don't show it twice.
            error = !string.IsNullOrWhiteSpace(detail) && title is not null && detail.StartsWith(title, StringComparison.OrdinalIgnoreCase)
                ? detail
                : string.Join(": ", new[] { title, detail }.Where(s => !string.IsNullOrWhiteSpace(s)));

            if (root.TryGetProperty("errors", out var errs))
            {
                if (errs.ValueKind == JsonValueKind.Array)
                {
                    errors.AddRange(errs.EnumerateArray().Select(e => e.ToString()));
                }
                else if (errs.ValueKind == JsonValueKind.Object) // ASP.NET model validation: { "Field": ["msg"] }
                {
                    foreach (var field in errs.EnumerateObject())
                        foreach (var msg in field.Value.EnumerateArray())
                            errors.Add($"{field.Name}: {msg}");
                }
            }

            if (root.TryGetProperty("metaError", out var meta) && meta.ValueKind != JsonValueKind.Null)
                metaError = JsonSerializer.Serialize(meta, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException)
        {
            // Not JSON (e.g. a plain 500 page): show the raw body below.
        }

        return new ApiResult<T>
        {
            Ok = false,
            Status = status,
            Error = string.IsNullOrWhiteSpace(error) ? $"Request failed with HTTP {status}" : error,
            Errors = errors,
            MetaError = metaError,
            RawBody = raw
        };
    }
}
