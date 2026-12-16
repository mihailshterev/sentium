namespace Sentium.Locus.Features.Export;

/// <summary>
/// Everything one export holds; also the JSON export's wire shape. Bump
/// <see cref="CurrentSchemaVersion"/> on any breaking change so a future import can tell versions apart.
/// </summary>
internal sealed record InventoryExportDocument(
    int SchemaVersion,
    DateTimeOffset ExportedAt,
    string? ExportedBy,
    bool IncludesPrivateFields,
    IReadOnlyList<ExportedLocation> Locations,
    IReadOnlyList<ExportedAsset> Assets)
{
    public const int CurrentSchemaVersion = 1;
}
