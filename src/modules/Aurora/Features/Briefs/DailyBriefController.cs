using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Sentium.Aurora.Features.Briefs;

[ApiController]
[Authorize]
[Route($"{AuroraRoutes.Prefix}/brief")]
internal sealed class DailyBriefController(DailyBriefService briefs) : ControllerBase
{
    /// <summary>
    /// Today's brief in the user's time zone, or its pending state with the time it is due.
    /// </summary>
    [HttpGet("today")]
    [ProducesResponseType<DailyBriefResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetToday(CancellationToken ct) => Ok(await briefs.GetTodayAsync(ct));

    /// <summary>
    /// Writes today's brief now, replacing one already written. The brief's realtime topic announces the result.
    /// </summary>
    /// <response code="409">A brief is already being written.</response>
    /// <response code="503">Too many briefs are queued; try again shortly.</response>
    [HttpPost("today/regenerate")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Regenerate(CancellationToken ct)
    {
        return await briefs.RequestRegenerateAsync(ct) switch
        {
            RegenerateOutcome.Queued => Accepted(),
            RegenerateOutcome.AlreadyGenerating => Problem(statusCode: StatusCodes.Status409Conflict, title: "Your brief is already being written."),
            _ => Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Too many briefs are queued; try again shortly."),
        };
    }
}
