using Microsoft.EntityFrameworkCore;
using Sentium.Core.Results;
using Sentium.Infrastructure.Security;
using Sentium.Locus.Common;
using Sentium.Locus.Data;
using Sentium.Locus.Entities;
using Sentium.Locus.Features.Assets;
using Sentium.Locus.Features.Locations;

namespace Sentium.Locus.Features.Export;

internal sealed class InventoryExportService(
    LocusDbContext db,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IInventoryExportService
{
    public async Task<Result<InventoryExportDocument>> BuildAsync(AssetSearchQuery query, bool includePrivate, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var tree = await db.LoadLocationTreeAsync(ct);
        var assets = AssetSearch.ApplyFilters(db.Assets.AsNoTracking(), query, tree);

        if (await assets.CountAsync(ct) > LocusLimits.MaxExportAssets)
        {
            return Result<InventoryExportDocument>.Invalid(
                $"An export holds at most {LocusLimits.MaxExportAssets:N0} assets. Narrow the filters and try again.");
        }

        var exportedAssets = await LoadAssetsAsync(AssetSearch.ApplySort(assets, query.Sort), tree, includePrivate, ct);
        var exportedLocations = await LoadLocationsAsync(query, tree, includePrivate, ct);

        return Result<InventoryExportDocument>.Success(new InventoryExportDocument(
            InventoryExportDocument.CurrentSchemaVersion,
            timeProvider.GetUtcNow(),
            currentUser.UserName,
            includePrivate,
            exportedLocations,
            exportedAssets));
    }

    private static async Task<List<ExportedAsset>> LoadAssetsAsync(
        IQueryable<Asset> assets,
        LocationTree tree,
        bool includePrivate,
        CancellationToken ct)
    {
        var rows = await assets
            .Select(a => new
            {
                a.Id,
                a.DisplayName,
                a.Category,
                a.LocationId,
                a.Manufacturer,
                a.ModelNumber,
                a.SerialNumber,
                a.PurchaseDate,
                a.LastServicedDate,
                a.WarrantyInfo,
                a.PhysicalDescription,
                a.Instructions,
                AgentInstructions = includePrivate ? a.AgentInstructions : null,
                a.IsAgentAccessible,
                a.Tags,
                a.CreatedAt,
                a.CreatedBy,
                a.UpdatedAt,
                a.UpdatedBy,
                Attachments = a.Attachments
                    .OrderBy(x => x.CreatedAt)
                    .Select(x => new ExportedAttachment(x.FileName, x.Kind, x.ContentType, x.SizeBytes, x.CreatedAt))
                    .ToList()
            })
            .ToListAsync(ct);

        return [.. rows.Select(r => new ExportedAsset(
            r.Id,
            r.DisplayName,
            r.Category,
            r.LocationId,
            tree.GetPathString(r.LocationId),
            r.Manufacturer,
            r.ModelNumber,
            r.SerialNumber,
            r.PurchaseDate,
            r.LastServicedDate,
            r.WarrantyInfo,
            r.PhysicalDescription,
            r.Instructions,
            r.AgentInstructions,
            r.IsAgentAccessible,
            r.Tags,
            r.Attachments,
            r.CreatedAt,
            r.CreatedBy,
            r.UpdatedAt,
            r.UpdatedBy))];
    }

    private async Task<List<ExportedLocation>> LoadLocationsAsync(
        AssetSearchQuery query,
        LocationTree tree,
        bool includePrivate,
        CancellationToken ct)
    {
        var locations = db.Locations.AsNoTracking();

        if (query.LocationId is { } locationId)
        {
            var locationIds = query.IncludeSubLocations ? tree.GetSubtreeIds(locationId).ToList() : [locationId];
            locations = locations.Where(l => locationIds.Contains(l.Id));
        }

        var rows = await locations
            .Select(l => new
            {
                l.Id,
                l.ParentLocationId,
                l.Name,
                l.Description,
                AccessNotes = includePrivate ? l.AccessNotes : null,
                l.CreatedAt,
                l.UpdatedAt
            })
            .ToListAsync(ct);

        return [.. rows
            .Select(r => new ExportedLocation(
                r.Id,
                r.ParentLocationId,
                r.Name,
                tree.GetPathString(r.Id),
                r.Description,
                r.AccessNotes,
                r.CreatedAt,
                r.UpdatedAt))
            .OrderBy(l => l.Path, StringComparer.OrdinalIgnoreCase)];
    }
}
