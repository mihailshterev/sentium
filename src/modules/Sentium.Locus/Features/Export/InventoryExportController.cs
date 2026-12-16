using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sentium.Core.Results;
using Sentium.Infrastructure.Results;
using Sentium.Locus.Features.Assets;

namespace Sentium.Locus.Features.Export;

[ApiController]
[Authorize]
[Route($"{LocusRoutes.Prefix}/export")]
internal sealed class InventoryExportController(
    IInventoryExportService exportService,
    IEnumerable<IInventoryExportWriter> writers) : ControllerBase
{
    private const string FileNameDateFormat = "yyyy-MM-dd";

    /// <summary>
    /// Downloads the assets matching the same filters as <c>GET assets</c> (paging is ignored), together
    /// with the locations in scope. Location access notes and agent instructions are left out unless
    /// <paramref name="includePrivate"/> is set.
    /// </summary>
    /// <response code="400">Invalid filters, an unknown format, or more assets than one export may hold.</response>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export(
        [FromQuery] AssetSearchQuery query,
        [FromQuery] ExportFormat format = ExportFormat.Xlsx,
        [FromQuery] bool includePrivate = false,
        CancellationToken ct = default)
    {
        var writer = writers.FirstOrDefault(w => w.Format == format);
        if (writer is null)
        {
            return Result<InventoryExportDocument>.Invalid($"Unknown export format '{format}'.").ToActionResult(this);
        }

        var result = await exportService.BuildAsync(query, includePrivate, ct);
        if (!result.IsSuccess)
        {
            return result.ToActionResult(this);
        }

        var document = result.Value!;
        await using var content = new MemoryStream();
        await writer.WriteAsync(document, content, ct);

        var fileName = $"inventory-{document.ExportedAt.ToString(FileNameDateFormat, CultureInfo.InvariantCulture)}.{writer.FileExtension}";
        return File(content.ToArray(), writer.ContentType, fileName);
    }
}
