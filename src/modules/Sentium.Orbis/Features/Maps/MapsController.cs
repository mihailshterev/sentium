using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sentium.Orbis.Common;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// The offline maps and the places on them. Map files are served whole with range support (the renderer reads tiles
/// by byte range), behind the normal sign-in like the rest of the library.
/// </summary>
[ApiController]
[Authorize]
[Route(OrbisRoutes.Prefix)]
[RequiresLibrary]
internal sealed class MapsController(MapLibrary maps, PlaceSearch places) : ControllerBase
{
    private const string PmTilesContentType = "application/vnd.pmtiles";
    private const int DefaultPlaces = 20;

    [HttpGet("maps")]
    [ProducesResponseType(typeof(IReadOnlyList<MapFileDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) => Ok(await maps.ListAsync(ct));

    [HttpGet("maps/{fileName}")]
    [HttpHead("maps/{fileName}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status206PartialContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult Get(string fileName)
    {
        var path = maps.Resolve(fileName);
        if (path is null)
        {
            return NotFound();
        }

        Response.Headers.CacheControl = "private, max-age=3600";
        return PhysicalFile(path, PmTilesContentType, enableRangeProcessing: true);
    }

    [HttpGet("places")]
    [ProducesResponseType(typeof(IReadOnlyList<PlaceDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Find(
        [FromQuery] string q,
        [FromQuery] string? map = null,
        [FromQuery] int limit = DefaultPlaces,
        CancellationToken ct = default)
    {
        return Ok(await places.FindAsync(q ?? string.Empty, limit, map, ct));
    }

    [HttpGet("places/in-bounds")]
    [ProducesResponseType(typeof(IReadOnlyList<PlaceDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> InBounds(
        [FromQuery] double west,
        [FromQuery] double south,
        [FromQuery] double east,
        [FromQuery] double north,
        [FromQuery] int limit = PlaceSearch.MaxResults,
        CancellationToken ct = default)
    {
        if (south > north || west > east || south < -90 || north > 90 || west < -180 || east > 180)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, detail: "The bounds must be west ≤ east and south ≤ north, in degrees.");
        }

        return Ok(await places.InBoundsAsync(west, south, east, north, limit, ct));
    }
}
