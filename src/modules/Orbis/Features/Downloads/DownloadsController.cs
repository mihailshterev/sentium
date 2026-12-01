using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sentium.Core.Constants;
using Sentium.Infrastructure.Results;
using Sentium.Infrastructure.Security;
using Sentium.Orbis.Common;

namespace Sentium.Orbis.Features.Downloads;

/// <summary>
/// Adding books from the Kiwix catalog. Downloads change what the whole household's library holds, so only a Sovereign
/// manages them.
/// </summary>
[ApiController]
[Authorize(Roles = SecurityRoles.Sovereign)]
[Route(OrbisRoutes.Prefix + "/downloads")]
[RequiresLibrary]
internal sealed class DownloadsController(DownloadService downloads, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<BookDownloadDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await downloads.ListAsync(ct));

    [HttpPost]
    [ProducesResponseType(typeof(BookDownloadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Queue([FromBody] QueueDownloadRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        return (await downloads.QueueAsync(request.CatalogEntryId, currentUser.UserId, ct)).ToActionResult(this);
    }

    [HttpPost("{id:guid}/pause")]
    [ProducesResponseType(typeof(BookDownloadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Pause(Guid id, CancellationToken ct) => (await downloads.PauseAsync(id, ct)).ToActionResult(this);

    [HttpPost("{id:guid}/resume")]
    [ProducesResponseType(typeof(BookDownloadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Resume(Guid id, CancellationToken ct) => (await downloads.ResumeAsync(id, ct)).ToActionResult(this);

    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(typeof(BookDownloadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct) => (await downloads.CancelAsync(id, ct)).ToActionResult(this);
}
