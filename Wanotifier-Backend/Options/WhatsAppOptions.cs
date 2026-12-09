namespace Wanotifier_Backend.Options;

/// <summary>
/// Settings for the Meta app and WhatsApp Cloud API. Bound from the "WhatsApp" section.
/// Secrets (AppSecret, DevAccessToken) belong in User Secrets locally and in a vault in production.
/// </summary>
public class WhatsAppOptions
{
    public const string SectionName = "WhatsApp";

    /// <summary>Graph API version, e.g. "v23.0". Keep it on a supported version.</summary>
    public string GraphApiVersion { get; set; } = "v23.0";

    public string GraphBaseUrl { get; set; } = "https://graph.facebook.com";

    /// <summary>Meta App ID (App Dashboard → App settings → Basic).</summary>
    public string AppId { get; set; } = string.Empty;

    /// <summary>Meta App Secret. Used for code exchange and webhook signature checks. SECRET.</summary>
    public string AppSecret { get; set; } = string.Empty;

    /// <summary>Embedded Signup configuration ID (Facebook Login for Business → Configurations).</summary>
    public string EmbeddedSignupConfigId { get; set; } = string.Empty;

    /// <summary>Any string you choose; must match what you enter in the Meta webhook settings.</summary>
    public string WebhookVerifyToken { get; set; } = string.Empty;

    /// <summary>When true, POST webhooks without a valid X-Hub-Signature-256 are rejected.</summary>
    public bool ValidateWebhookSignature { get; set; } = true;

    /// <summary>Your own test account (API Setup page) for local development.</summary>
    public DevAccountOptions DevAccount { get; set; } = new();
}

public class DevAccountOptions
{
    public string WabaId { get; set; } = string.Empty;
    public string PhoneNumberId { get; set; } = string.Empty;

    /// <summary>System user permanent token for your test WABA. SECRET.</summary>
    public string AccessToken { get; set; } = string.Empty;
}
