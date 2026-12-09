namespace Wanotifier_Backend.Data.Entities;

/// <summary>A customer of the CRM (one business). Everything else hangs off a tenant.</summary>
public class Tenant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<WhatsAppAccount> WhatsAppAccounts { get; set; } = new();
}

/// <summary>A WhatsApp Business Account (WABA) connected to a tenant.</summary>
public class WhatsAppAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TenantId { get; set; }
    public Tenant? Tenant { get; set; }

    /// <summary>Meta WABA ID ("Messaging account ID").</summary>
    public string WabaId { get; set; } = string.Empty;

    public string? Name { get; set; }

    /// <summary>Business integration token, encrypted with ASP.NET Data Protection. Never store it in plain text.</summary>
    public string AccessTokenProtected { get; set; } = string.Empty;

    public bool WebhooksSubscribed { get; set; }
    public OnboardingSource Source { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<PhoneNumber> PhoneNumbers { get; set; } = new();
    public List<MessageTemplate> Templates { get; set; } = new();
}

public enum OnboardingSource
{
    DevTestAccount = 0,
    EmbeddedSignup = 1
}

public class PhoneNumber
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WhatsAppAccountId { get; set; }
    public WhatsAppAccount? WhatsAppAccount { get; set; }

    /// <summary>Meta phone number ID (not the phone number itself).</summary>
    public string PhoneNumberId { get; set; } = string.Empty;
    public string? DisplayPhoneNumber { get; set; }
    public string? VerifiedName { get; set; }
    public string? QualityRating { get; set; }
    public bool IsRegistered { get; set; }

    /// <summary>Two-step verification PIN set on register, encrypted.</summary>
    public string? PinProtected { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public class MessageTemplate
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WhatsAppAccountId { get; set; }
    public WhatsAppAccount? WhatsAppAccount { get; set; }

    /// <summary>Template ID returned by Meta.</summary>
    public string? MetaTemplateId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Language { get; set; } = "en_US";
    public string Category { get; set; } = "MARKETING";

    /// <summary>PENDING, APPROVED, REJECTED, PAUSED, DISABLED...</summary>
    public string Status { get; set; } = "PENDING";
    public string? RejectedReason { get; set; }
    public string? QualityScore { get; set; }

    /// <summary>The components array exactly as sent to / returned by Meta.</summary>
    public string ComponentsJson { get; set; } = "[]";

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>Raw log of every webhook received. Useful for debugging and replay.</summary>
public class WebhookEvent
{
    public long Id { get; set; }
    public string? WabaId { get; set; }
    public string? Field { get; set; }
    public string Payload { get; set; } = string.Empty;
    public bool Processed { get; set; }
    public string? Error { get; set; }
    public DateTime ReceivedAtUtc { get; set; } = DateTime.UtcNow;
}
