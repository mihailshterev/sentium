using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sentium.Core.Constants;
using Sentium.Core.Results;
using Sentium.Orbis.Common;

namespace Sentium.Orbis.Features.Catalog;

/// <summary>
/// The cached Kiwix catalog, for choosing books to download. Sovereign-only, like the downloads it leads to.
/// </summary>
[ApiController]
[Authorize(Roles = SecurityRoles.Sovereign)]
[Route(OrbisRoutes.Prefix + "/catalog")]
[RequiresLibrary]
internal sealed class CatalogController(CatalogQueryService catalog, CatalogRefresher refresher) : ControllerBase
{
    private const string IllustrationContentType = "image/png";

    [HttpGet]
    [ProducesResponseType(typeof(PagedResponse<CatalogEntryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] CatalogQuery query, CancellationToken ct) => Ok(await catalog.ListAsync(query, ct));

    [HttpGet("status")]
    [ProducesResponseType(typeof(CatalogStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStatus(CancellationToken ct) => Ok(await catalog.GetStatusAsync(ct));

    [HttpGet("facets")]
    [ProducesResponseType(typeof(CatalogFacetsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFacets(CancellationToken ct) => Ok(await catalog.GetFacetsAsync(ct));

    /// <summary>
    /// Fetches the catalog now. Answers with the catalog status either way; offline is reported in it, not as an error.
    /// </summary>
    [HttpPost("refresh")]
    [ProducesResponseType(typeof(CatalogStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        await refresher.RefreshAsync(ct);
        return Ok(await catalog.GetStatusAsync(ct));
    }

    [HttpGet("{id:guid}/illustration")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetIllustration(Guid id, CancellationToken ct)
    {
        var illustration = await catalog.GetIllustrationAsync(id, ct);
        if (illustration is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "private, max-age=86400";
        return File(illustration, IllustrationContentType);
    }
}
