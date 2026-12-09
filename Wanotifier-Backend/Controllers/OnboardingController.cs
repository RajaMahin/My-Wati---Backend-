using Microsoft.AspNetCore.Mvc;
using Wanotifier_Backend.Contracts;
using Wanotifier_Backend.Services;

namespace Wanotifier_Backend.Controllers;

[ApiController]
[Route("api/onboarding")]
public class OnboardingController : ControllerBase
{
    private readonly OnboardingService _onboarding;
    private readonly IWebHostEnvironment _env;

    public OnboardingController(OnboardingService onboarding, IWebHostEnvironment env)
    {
        _onboarding = onboarding;
        _env = env;
    }

    /// <summary>App ID + Embedded Signup config ID the frontend needs to launch FB.login.</summary>
    [HttpGet("embedded-signup/config")]
    public EmbeddedSignupConfigDto GetConfig() => _onboarding.GetEmbeddedSignupConfig();

    /// <summary>
    /// Called by the frontend after the Embedded Signup popup finishes.
    /// Exchanges the code, subscribes webhooks, registers the number and saves the account.
    /// </summary>
    [HttpPost("embedded-signup/complete")]
    public Task<OnboardingResultDto> Complete(CompleteEmbeddedSignupRequest req, CancellationToken ct)
        => _onboarding.CompleteEmbeddedSignupAsync(req, ct);

    /// <summary>Development only: connect your own test WABA (from User Secrets) to a tenant.</summary>
    [HttpPost("dev/connect-test-account")]
    public async Task<ActionResult<OnboardingResultDto>> ConnectDev(ConnectDevAccountRequest req, CancellationToken ct)
    {
        if (!_env.IsDevelopment()) return NotFound();
        return await _onboarding.ConnectDevAccountAsync(req, ct);
    }
}
