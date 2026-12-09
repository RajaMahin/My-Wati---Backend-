using System.Security.Cryptography;
using System.Text;

namespace Wanotifier_Backend.Webhooks;

/// <summary>Checks Meta's X-Hub-Signature-256 header: "sha256=" + HMAC-SHA256(rawBody, appSecret).</summary>
public static class WebhookSignatureValidator
{
    public static bool IsValid(byte[] rawBody, string? signatureHeader, string appSecret)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || !signatureHeader.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
            return false;

        var expected = HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), rawBody);
        byte[] provided;
        try { provided = Convert.FromHexString(signatureHeader["sha256=".Length..]); }
        catch (FormatException) { return false; }

        return CryptographicOperations.FixedTimeEquals(expected, provided);
    }
}
