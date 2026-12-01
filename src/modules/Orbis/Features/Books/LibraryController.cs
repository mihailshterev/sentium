using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sentium.Core.Constants;
using Sentium.Infrastructure.Security;
using Sentium.Orbis.Common;
using Sentium.Orbis.Contracts.Models;
using Sentium.Orbis.Features.Kiwix;
using Sentium.Orbis.Features.Maintenance;
using Sentium.Orbis.Features.Search;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// The household library: every signed-in user can browse and search it; only a Sovereign sees inactive books and
/// updates, asks for a rescan and deletes books. Only the status answers while the library is switched off.
/// </summary>
[ApiController]
[Authorize]
[Route(OrbisRoutes.Prefix)]
internal sealed class LibraryController(
    LibraryCatalog catalog,
    LibrarySearchService search,
    KiwixClient kiwix,
    LibraryScanSignal scanSignal,
    BookRemover remover,
    UpdateChecker updates,
    ICurrentUser currentUser,
    LibraryGate gate) : ControllerBase
{
    private const string IllustrationContentType = "image/png";

    [HttpGet("status")]
    [ProducesResponseType(typeof(LibraryStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken ct)
    {
        if (!gate.IsConfigured)
        {
            return Ok(new LibraryStatusDto(false, false, false, 0, 0));
        }

        if (!await gate.IsOnAsync(ct))
        {
            return Ok(new LibraryStatusDto(true, false, false, 0, 0));
        }

        var reachable = kiwix.IsReachableAsync(ct);
        var books = await catalog.GetActiveAsync(ct);
        return Ok(new LibraryStatusDto(true, true, await reachable, books.Count, books.Sum(b => (long)b.ArticleCount)));
    }

    /// <summary>
    /// With <paramref name="all"/> (Sovereigns) also the books that are not served, and the update each served book has
    /// in the cached catalog.
    /// </summary>
    [HttpGet("books")]
    [RequiresLibrary]
    [ProducesResponseType(typeof(IReadOnlyList<BookDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListBooks([FromQuery] bool all, CancellationToken ct)
    {
        var manage = all && currentUser.IsSovereign;
        var books = manage ? await catalog.ListAllAsync(ct) : await catalog.GetActiveAsync(ct);

        var index = await catalog.GetIndexProgressAsync(ct);
        var available = manage ? await updates.FindUpdatesAsync(ct) : new Dictionary<Guid, BookUpdateDto>();
        return Ok(books.Select(b => BookDto.From(b, index.GetValueOrDefault(b.Id), available.GetValueOrDefault(b.Id))).ToList());
    }

    [HttpGet("books/{id:guid}/illustration")]
    [RequiresLibrary]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetIllustration(Guid id, CancellationToken ct)
    {
        var illustration = await catalog.GetIllustrationAsync(id, ct);
        if (illustration is not { Length: > 0 })
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "private, max-age=86400";
        return File(illustration, IllustrationContentType);
    }

    [HttpPost("books/rescan")]
    [Authorize(Roles = SecurityRoles.Sovereign)]
    [RequiresLibrary]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    public IActionResult Rescan()
    {
        scanSignal.Notify();
        return Accepted();
    }

    /// <summary>
    /// Deletes the book's file from disk along with its index; an older build of the same book, if any, is served instead.
    /// </summary>
    [HttpDelete("books/{id:guid}")]
    [Authorize(Roles = SecurityRoles.Sovereign)]
    [RequiresLibrary]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        return await remover.RemoveAsync(id, ct) ? NoContent() : NotFound();
    }

    [HttpGet("search")]
    [RequiresLibrary]
    [ProducesResponseType(typeof(IReadOnlyList<LibrarySearchHit>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Search([FromQuery] LibrarySearchRequest request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        return Ok(await search.SearchAsync(new LibrarySearchQuery(request.Q, request.Limit, request.Book, request.Language), ct));
    }
}
