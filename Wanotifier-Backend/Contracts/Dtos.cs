using System.ComponentModel.DataAnnotations;

namespace Wanotifier_Backend.Contracts;

// ------------------------------------------------------------------ Tenants

public record CreateTenantRequest([Required, MaxLength(200)] string Name);

public record TenantDto(Guid Id, string Name, DateTime CreatedAtUtc, List<WhatsAppAccountDto> WhatsAppAccounts);

public record WhatsAppAccountDto(
    Guid Id, 
    string WabaId, 
    string? Name, 
    string Source, 
    bool WebhooksSubscribed,
    DateTime CreatedAtUtc, 
    List<PhoneNumberDto> PhoneNumbers);

public record PhoneNumberDto(
    Guid Id, string PhoneNumberId, string? DisplayPhoneNumber, string? VerifiedName,
    string? QualityRating, bool IsRegistered);

// ------------------------------------------------------------------ Onboarding

public record EmbeddedSignupConfigDto(string AppId, string ConfigId, string GraphApiVersion);

/// <summary>
/// What the frontend sends after the Embedded Signup popup finishes:
/// the code from FB.login and the IDs from the WA_EMBEDDED_SIGNUP message event.
/// Give TenantId to attach to an existing tenant, or TenantName to create one.
/// </summary>
public class CompleteEmbeddedSignupRequest
{
    public Guid? TenantId { get; set; }
    [MaxLength(200)] public string? TenantName { get; set; }

    [Required] public string Code { get; set; } = string.Empty;
    [Required] public string WabaId { get; set; } = string.Empty;
    [Required] public string PhoneNumberId { get; set; } = string.Empty;

    /// <summary>True when the number comes from the WhatsApp Business app (coexistence): it is already registered.</summary>
    public bool IsCoexistence { get; set; }
}

public class ConnectDevAccountRequest
{
    public Guid? TenantId { get; set; }
    [MaxLength(200)] public string? TenantName { get; set; } = "My Test Business";
}

public record OnboardingStepResult(string Step, bool Success, string? Error = null);

public record OnboardingResultDto(Guid TenantId, Guid WhatsAppAccountId, string WabaId, List<OnboardingStepResult> Steps);

// ------------------------------------------------------------------ Templates

public class CreateTemplateRequest
{
    [Required] public Guid WhatsAppAccountId { get; set; }

    /// <summary>Lowercase letters, digits and underscores only.</summary>
    [Required, MaxLength(512)] public string Name { get; set; } = string.Empty;

    /// <summary>e.g. en_US, en, ur, ar.</summary>
    [Required] public string Language { get; set; } = "en_US";

    /// <summary>MARKETING or UTILITY. (AUTHENTICATION has its own fixed format and is not supported here yet.)</summary>
    [Required] public string Category { get; set; } = "MARKETING";

    public TemplateHeaderDto? Header { get; set; }
    [Required] public TemplateBodyDto Body { get; set; } = new();
    public TemplateFooterDto? Footer { get; set; }
    public List<TemplateButtonDto> Buttons { get; set; } = new();
}

public class TemplateHeaderDto
{
    /// <summary>TEXT, IMAGE, VIDEO, DOCUMENT or LOCATION.</summary>
    public string Format { get; set; } = "TEXT";

    /// <summary>For TEXT headers. May contain one variable: {{1}}.</summary>
    public string? Text { get; set; }

    /// <summary>Sample value for the header variable, if any.</summary>
    public string? Example { get; set; }

    /// <summary>For media headers: the handle from the Resumable Upload API (header_handle example).</summary>
    public string? MediaHandle { get; set; }
}

public class TemplateBodyDto
{
    /// <summary>Body text with positional variables {{1}}, {{2}}, ...</summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>One sample value per variable, in order.</summary>
    public List<string> Examples { get; set; } = new();
}

public class TemplateFooterDto
{
    public string Text { get; set; } = string.Empty;
}

public class TemplateButtonDto
{
    /// <summary>QUICK_REPLY, URL, PHONE_NUMBER or COPY_CODE.</summary>
    public string Type { get; set; } = "QUICK_REPLY";
    public string? Text { get; set; }

    /// <summary>URL buttons. May end with one variable, e.g. https://shop.com/order/{{1}}.</summary>
    public string? Url { get; set; }

    /// <summary>Sample for a URL variable, or the sample code for COPY_CODE.</summary>
    public string? Example { get; set; }

    /// <summary>PHONE_NUMBER buttons, international format e.g. +923001234567.</summary>
    public string? PhoneNumber { get; set; }
}

public record TemplateDto(
    Guid Id, Guid WhatsAppAccountId, string? MetaTemplateId, string Name, string Language,
    string Category, string Status, string? RejectedReason, string? QualityScore,
    object Components, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

public record TemplateSyncResultDto(int Added, int Updated, int Removed, int Total);

public class SendTestTemplateRequest
{
    /// <summary>Recipient in international format without '+', e.g. 923001234567.</summary>
    [Required] public string To { get; set; } = string.Empty;

    /// <summary>Our PhoneNumber.Id to send from. Defaults to the account's first registered number.</summary>
    public Guid? FromPhoneNumberId { get; set; }

    public List<string> BodyParameters { get; set; } = new();
    public string? HeaderTextParameter { get; set; }

    /// <summary>Public URL of the image/video/document for media headers.</summary>
    public string? HeaderMediaUrl { get; set; }

    /// <summary>Value for the {{1}} at the end of a dynamic URL button (first such button).</summary>
    public string? UrlButtonParameter { get; set; }
}

public record SendMessageResultDto(string? MessageId, string? WaId, string? MessageStatus);

public class SendTextRequest
{
    [Required] public Guid WhatsAppAccountId { get; set; }
    public Guid? FromPhoneNumberId { get; set; }
    [Required] public string To { get; set; } = string.Empty;
    [Required, MaxLength(4096)] public string Text { get; set; } = string.Empty;
}
