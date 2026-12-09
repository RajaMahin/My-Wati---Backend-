using System.Net;
using Wanotifier_Backend.WhatsApp.Models;

namespace Wanotifier_Backend.WhatsApp;

/// <summary>Thrown when the Graph API returns a non-success status. Carries Meta's error details.</summary>
public class WhatsAppApiException : Exception
{
    public HttpStatusCode StatusCode { get; }
    public GraphError? Error { get; }
    public string RawBody { get; }

    public WhatsAppApiException(HttpStatusCode statusCode, GraphError? error, string rawBody)
        : base(BuildMessage(statusCode, error))
    {
        StatusCode = statusCode;
        Error = error;
        RawBody = rawBody;
    }

    private static string BuildMessage(HttpStatusCode status, GraphError? error)
    {
        if (error is null) return $"WhatsApp API call failed with HTTP {(int)status}.";
        var userMsg = string.IsNullOrWhiteSpace(error.ErrorUserMsg) ? "" : $" {error.ErrorUserMsg}";
        return $"WhatsApp API error {error.Code}{(error.ErrorSubcode is null ? "" : "/" + error.ErrorSubcode)}: {error.Message}.{userMsg}";
    }
}
