using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wanotifier_Backend.WhatsApp.Models;

public class GraphErrorEnvelope
{
    [JsonPropertyName("error")] public GraphError? Error { get; set; }
}

public class GraphError
{
    [JsonPropertyName("message")] public string? Message { get; set; }
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("code")] public int Code { get; set; }
    [JsonPropertyName("error_subcode")] public int? ErrorSubcode { get; set; }
    [JsonPropertyName("error_user_title")] public string? ErrorUserTitle { get; set; }
    [JsonPropertyName("error_user_msg")] public string? ErrorUserMsg { get; set; }
    [JsonPropertyName("fbtrace_id")] public string? FbTraceId { get; set; }
}

public class GraphPaged<T>
{
    [JsonPropertyName("data")] public List<T> Data { get; set; } = new();
    [JsonPropertyName("paging")] public GraphPaging? Paging { get; set; }
}

public class GraphPaging
{
    [JsonPropertyName("cursors")] public GraphCursors? Cursors { get; set; }
    [JsonPropertyName("next")] public string? Next { get; set; }
}

public class GraphCursors
{
    [JsonPropertyName("before")] public string? Before { get; set; }
    [JsonPropertyName("after")] public string? After { get; set; }
}

public class SuccessResponse
{
    [JsonPropertyName("success")] public bool Success { get; set; }
}

public class TokenExchangeResponse
{
    [JsonPropertyName("access_token")] public string AccessToken { get; set; } = string.Empty;
    [JsonPropertyName("token_type")] public string? TokenType { get; set; }
    [JsonPropertyName("expires_in")] public long? ExpiresIn { get; set; }
}

public class PhoneNumberInfo
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("display_phone_number")] public string? DisplayPhoneNumber { get; set; }
    [JsonPropertyName("verified_name")] public string? VerifiedName { get; set; }
    [JsonPropertyName("quality_rating")] public string? QualityRating { get; set; }
    [JsonPropertyName("code_verification_status")] public string? CodeVerificationStatus { get; set; }
}

public class WabaInfo
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("currency")] public string? Currency { get; set; }
    [JsonPropertyName("timezone_id")] public string? TimezoneId { get; set; }
}

public class TemplateInfo
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("language")] public string Language { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
    [JsonPropertyName("rejected_reason")] public string? RejectedReason { get; set; }
    [JsonPropertyName("quality_score")] public JsonElement? QualityScore { get; set; }
    [JsonPropertyName("components")] public JsonElement Components { get; set; }
}

public class CreateTemplateResponse
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("status")] public string Status { get; set; } = string.Empty;
    [JsonPropertyName("category")] public string Category { get; set; } = string.Empty;
}

public class SendMessageResponse
{
    [JsonPropertyName("messaging_product")] public string? MessagingProduct { get; set; }
    [JsonPropertyName("contacts")] public List<SendMessageContact> Contacts { get; set; } = new();
    [JsonPropertyName("messages")] public List<SendMessageId> Messages { get; set; } = new();
}

public class SendMessageContact
{
    [JsonPropertyName("input")] public string? Input { get; set; }
    [JsonPropertyName("wa_id")] public string? WaId { get; set; }
}

public class SendMessageId
{
    [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
    [JsonPropertyName("message_status")] public string? MessageStatus { get; set; }
}
