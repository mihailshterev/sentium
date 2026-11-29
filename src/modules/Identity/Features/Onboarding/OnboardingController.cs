using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sentium.Identity.Entities;
using Sentium.Infrastructure.Security;

namespace Sentium.Identity.Features.Onboarding;

/// <summary>
/// The signed-in user's welcome flow. Every change answers with the whole state; a refused one (409) carries the
/// stored state, so the portal can reconcile without another request.
/// </summary>
[ApiController]
[Authorize]
[Route($"{IdentityRoutes.Prefix}/onboarding")]
internal sealed class OnboardingController(IOnboardingService onboarding, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(OnboardingStateDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        return Ok(await onboarding.GetAsync(userId, ct));
    }

    /// <response code="400">The step is not part of the flow, cannot be skipped, or is not reachable yet.</response>
    /// <response code="404">The user has no welcome flow.</response>
    /// <response code="409">The version is stale; the body is the stored state.</response>
    [HttpPost("steps/{step}")]
    [ProducesResponseType(typeof(OnboardingStateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(OnboardingStateDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CompleteStep(string step, [FromBody] CompleteOnboardingStepRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        return ToActionResult(await onboarding.CompleteStepAsync(userId, step, request.Outcome, request.Version, ct));
    }

    /// <response code="404">The user has no welcome flow.</response>
    /// <response code="409">The version is stale; the body is the stored state.</response>
    [HttpPost("finish")]
    [ProducesResponseType(typeof(OnboardingStateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(OnboardingStateDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Finish([FromBody] FinishOnboardingRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        return ToActionResult(await onboarding.FinishAsync(userId, request.Version, ct));
    }

    /// <summary>
    /// Starts the welcome flow over (Profile → "Replay welcome"), as a Sovereign's or a Member's by current role.
    /// </summary>
    [HttpPost("restart")]
    [ProducesResponseType(typeof(OnboardingStateDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Restart(CancellationToken ct)
    {
        if (currentUser.UserId is not { } userId)
        {
            return Unauthorized();
        }

        var flow = currentUser.IsSovereign ? OnboardingFlow.Sovereign : OnboardingFlow.Member;
        return Ok(await onboarding.RestartAsync(userId, flow, ct));
    }

    private IActionResult ToActionResult(OnboardingChangeResult result)
    {
        return result.Status switch
        {
            OnboardingChangeStatus.Succeeded => Ok(result.State),
            OnboardingChangeStatus.NotFound => NotFound(),
            OnboardingChangeStatus.Invalid => Problem(detail: result.Error, statusCode: StatusCodes.Status400BadRequest),
            _ => Conflict(result.State),
        };
    }
}
