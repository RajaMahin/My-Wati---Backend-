using System.ComponentModel.DataAnnotations;
using Wanotifier_Web.Services;

namespace Wanotifier_Web.Models;

/// <summary>An API failure to show on a page (rendered by Views/Shared/_ApiError.cshtml).</summary>
public class ApiErrorViewModel
{
    public int Status { get; init; }
    public string? Error { get; init; }
    public List<string> Errors { get; init; } = new();
    public string? MetaError { get; init; }
    public string? RawBody { get; init; }

    public static ApiErrorViewModel From<T>(ApiResult<T> r) => new()
    {
        Status = r.Status, Error = r.Error, Errors = r.Errors, MetaError = r.MetaError, RawBody = r.RawBody
    };
}

// ------------------------------------------------------------------ Tenants

public class TenantsIndexViewModel
{
    public List<TenantDto> Tenants { get; set; } = new();
    public ApiErrorViewModel? LoadError { get; set; }
}

// ------------------------------------------------------------------ Templates

public class TemplatesIndexViewModel
{
    public TenantDto Tenant { get; set; } = default!;
    public List<TemplateDto> Templates { get; set; } = new();
    public Guid? AccountId { get; set; }
    public string? Status { get; set; }
    public ApiErrorViewModel? LoadError { get; set; }
}

/// <summary>Flat form for the template editor; mapped to CreateTemplateRequest before calling the API.</summary>
public class TemplateFormViewModel
{
    public Guid TenantId { get; set; }
    public TenantDto? Tenant { get; set; }

    [Required] public Guid WhatsAppAccountId { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    [Required] public string Language { get; set; } = "en_US";
    [Required] public string Category { get; set; } = "MARKETING";

    /// <summary>NONE, TEXT, IMAGE, VIDEO, DOCUMENT or LOCATION.</summary>
    public string HeaderFormat { get; set; } = "NONE";
    public string? HeaderText { get; set; }
    public string? HeaderExample { get; set; }
    public string? HeaderMediaHandle { get; set; }

    [Required] public string BodyText { get; set; } = string.Empty;

    /// <summary>One sample value per line, in the order of {{1}}, {{2}}, ...</summary>
    public string? BodyExamples { get; set; }

    public string? FooterText { get; set; }

    public List<TemplateButtonForm> Buttons { get; set; } = new();

    // Results to show after Validate / Create
    public TemplateValidationResultDto? Validation { get; set; }
    public string? PayloadJson { get; set; }
    public ApiErrorViewModel? ApiError { get; set; }

    public const int MaxButtons = 3;

    public void PadButtons()
    {
        while (Buttons.Count < MaxButtons) Buttons.Add(new TemplateButtonForm());
    }

    public CreateTemplateRequest ToRequest() => new()
    {
        WhatsAppAccountId = WhatsAppAccountId,
        Name = Name.Trim(),
        Language = Language.Trim(),
        Category = Category,
        Header = HeaderFormat == "NONE" ? null : new TemplateHeaderDto
        {
            Format = HeaderFormat,
            Text = HeaderFormat == "TEXT" ? HeaderText : null,
            Example = HeaderFormat == "TEXT" && !string.IsNullOrWhiteSpace(HeaderExample) ? HeaderExample : null,
            MediaHandle = HeaderFormat is "IMAGE" or "VIDEO" or "DOCUMENT" ? HeaderMediaHandle : null
        },
        Body = new TemplateBodyDto { Text = BodyText, Examples = SplitLines(BodyExamples) },
        Footer = string.IsNullOrWhiteSpace(FooterText) ? null : new TemplateFooterDto { Text = FooterText },
        Buttons = Buttons.Where(b => !string.IsNullOrWhiteSpace(b.Type)).Select(b => new TemplateButtonDto
        {
            Type = b.Type!,
            Text = b.Text,
            Url = b.Type == "URL" ? b.Url : null,
            PhoneNumber = b.Type == "PHONE_NUMBER" ? b.PhoneNumber : null,
            Example = string.IsNullOrWhiteSpace(b.Example) ? null : b.Example
        }).ToList()
    };

    public static List<string> SplitLines(string? text) =>
        (text ?? string.Empty).Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
}

public class TemplateButtonForm
{
    /// <summary>Empty = not used. QUICK_REPLY, URL, PHONE_NUMBER or COPY_CODE.</summary>
    public string? Type { get; set; }
    public string? Text { get; set; }
    public string? Url { get; set; }
    public string? Example { get; set; }
    public string? PhoneNumber { get; set; }
}

public class SendTestViewModel
{
    public Guid TenantId { get; set; }
    public Guid TemplateId { get; set; }
    public TemplateDto? Template { get; set; }
    public WhatsAppAccountDto? Account { get; set; }
    public string? ComponentsJson { get; set; }

    [Required] public string To { get; set; } = string.Empty;
    public Guid? FromPhoneNumberId { get; set; }

    /// <summary>One value per line, in order of {{1}}, {{2}}, ...</summary>
    public string? BodyParameters { get; set; }
    public string? HeaderTextParameter { get; set; }
    public string? HeaderMediaUrl { get; set; }
    public string? UrlButtonParameter { get; set; }

    public SendMessageResultDto? Result { get; set; }
    public ApiErrorViewModel? ApiError { get; set; }
}

// ------------------------------------------------------------------ Messages

public class SendTextViewModel
{
    public Guid TenantId { get; set; }
    public TenantDto? Tenant { get; set; }

    [Required] public Guid WhatsAppAccountId { get; set; }
    public Guid? FromPhoneNumberId { get; set; }
    [Required] public string To { get; set; } = string.Empty;
    [Required, MaxLength(4096)] public string Text { get; set; } = string.Empty;

    public SendMessageResultDto? Result { get; set; }
    public ApiErrorViewModel? ApiError { get; set; }
}
