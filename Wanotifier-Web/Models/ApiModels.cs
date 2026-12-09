using System.Text.Json;

namespace Wanotifier_Web.Models;

// Copies of the backend's DTOs (Wanotifier-Backend/Contracts/Dtos.cs).
// Kept separate so the web project doesn't depend on the backend's EF Core / database code.

// ------------------------------------------------------------------ Tenants

public record CreateTenantRequest(string Name);

public record TenantDto(Guid Id, string Name, DateTime CreatedAtUtc, List<WhatsAppAccountDto> WhatsAppAccounts);

public record WhatsAppAccountDto(
    Guid Id, string WabaId, string? Name, string Source, bool WebhooksSubscribed,
    DateTime CreatedAtUtc, List<PhoneNumberDto> PhoneNumbers);

public record PhoneNumberDto(
    Guid Id, string PhoneNumberId, string? DisplayPhoneNumber, string? VerifiedName,
    string? QualityRating, bool IsRegistered);

// ------------------------------------------------------------------ Onboarding

public class ConnectDevAccountRequest
{
    public Guid? TenantId { get; set; }
    public string? TenantName { get; set; }
}

public record OnboardingStepResult(string Step, bool Success, string? Error = null);

public record OnboardingResultDto(Guid TenantId, Guid WhatsAppAccountId, string WabaId, List<OnboardingStepResult> Steps);

// ------------------------------------------------------------------ Templates

public class CreateTemplateRequest
{
    public Guid WhatsAppAccountId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Language { get; set; } = "en_US";
    public string Category { get; set; } = "MARKETING";
    public TemplateHeaderDto? Header { get; set; }
    public TemplateBodyDto Body { get; set; } = new();
    public TemplateFooterDto? Footer { get; set; }
    public List<TemplateButtonDto> Buttons { get; set; } = new();
}

public class TemplateHeaderDto
{
    public string Format { get; set; } = "TEXT";
    public string? Text { get; set; }
    public string? Example { get; set; }
    public string? MediaHandle { get; set; }
}

public class TemplateBodyDto
{
    public string Text { get; set; } = string.Empty;
    public List<string> Examples { get; set; } = new();
}

public class TemplateFooterDto
{
    public string Text { get; set; } = string.Empty;
}

public class TemplateButtonDto
{
    public string Type { get; set; } = "QUICK_REPLY";
    public string? Text { get; set; }
    public string? Url { get; set; }
    public string? Example { get; set; }
    public string? PhoneNumber { get; set; }
}

public record TemplateDto(
    Guid Id, Guid WhatsAppAccountId, string? MetaTemplateId, string Name, string Language,
    string Category, string Status, string? RejectedReason, string? QualityScore,
    JsonElement Components, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

public record TemplateSyncResultDto(int Added, int Updated, int Removed, int Total);

public record TemplateValidationResultDto(bool Valid, List<string> Errors, JsonElement? Payload);

public class SendTestTemplateRequest
{
    public string To { get; set; } = string.Empty;
    public Guid? FromPhoneNumberId { get; set; }
    public List<string> BodyParameters { get; set; } = new();
    public string? HeaderTextParameter { get; set; }
    public string? HeaderMediaUrl { get; set; }
    public string? UrlButtonParameter { get; set; }
}

public record SendMessageResultDto(string? MessageId, string? WaId, string? MessageStatus);

public class SendTextRequest
{
    public Guid WhatsAppAccountId { get; set; }
    public Guid? FromPhoneNumberId { get; set; }
    public string To { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
}
