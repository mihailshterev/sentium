using Sentium.Core.Results;
using Sentium.Locus.Features.Assets;

namespace Sentium.Locus.Features.Export;

internal interface IInventoryExportService
{
    /// <summary>
    /// Collects the assets matching <paramref name="query"/>'s filters (its paging is ignored), in its sort
    /// order, with the locations in scope: the filtered location's subtree, or every location. Private
    /// notes are only read when <paramref name="includePrivate"/> is set. Returns
    /// <see cref="ResultStatus.Invalid"/> when more assets match than one export may hold.
    /// </summary>
    Task<Result<InventoryExportDocument>> BuildAsync(AssetSearchQuery query, bool includePrivate, CancellationToken ct = default);
}
