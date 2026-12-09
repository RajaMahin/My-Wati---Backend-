using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Wanotifier_Backend.WhatsApp;

namespace Wanotifier_Backend.Services;

/// <summary>Turns known exceptions into clean ProblemDetails responses.</summary>
public class ApiExceptionHandler : IExceptionHandler
{
    private readonly ILogger<ApiExceptionHandler> _logger;

    public ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) => _logger = logger;

    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        ProblemDetails problem;
        switch (ex)
        {
            case ValidationFailedException v:
                problem = new ProblemDetails { Status = 400, Title = "Validation failed", Detail = v.Message };
                problem.Extensions["errors"] = v.Errors;
                break;

            case NotFoundException nf:
                problem = new ProblemDetails { Status = 404, Title = "Not found", Detail = nf.Message };
                break;

            case WhatsAppApiException wa:
                // 502: the request was fine on our side, Meta refused it. Pass Meta's reason to the UI.
                problem = new ProblemDetails { Status = 502, Title = "WhatsApp API error", Detail = wa.Message };
                problem.Extensions["metaError"] = wa.Error;
                break;

            default:
                _logger.LogError(ex, "Unhandled error on {Path}", ctx.Request.Path);
                return false; // let the default handler produce a 500
        }

        ctx.Response.StatusCode = problem.Status!.Value;
        await ctx.Response.WriteAsJsonAsync(problem, ct);
        return true;
    }
}
