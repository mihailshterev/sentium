namespace Sentium.Locus.Features.Export;

/// <summary>
/// The asset columns of the CSV and Excel exports, in order. Both writers read this list, so their
/// columns cannot drift apart.
/// </summary>
internal static class AssetExportColumns
{
    private const double NarrowWidth = 14;
    private const double MediumWidth = 20;
    private const double WideWidth = 32;
    private const double TextWidth = 48;
    private const double IdWidth = 38;

    public static IReadOnlyList<ExportColumn<ExportedAsset>> All { get; } =
    [
        new("Name", a => a.DisplayName, WideWidth),
        new("Category", a => a.Category, MediumWidth),
        new("Location", a => a.LocationPath, WideWidth),
        new("Manufacturer", a => a.Manufacturer, MediumWidth),
        new("Model", a => a.ModelNumber, MediumWidth),
        new("Serial number", a => a.SerialNumber, MediumWidth),
        new("Purchase date", a => a.PurchaseDate, NarrowWidth),
        new("Last serviced", a => a.LastServicedDate, NarrowWidth),
        new("Warranty", a => a.WarrantyInfo, WideWidth),
        new("Tags", a => a.Tags.Count == 0 ? null : string.Join(", ", a.Tags), WideWidth),
        new("Description", a => a.PhysicalDescription, TextWidth),
        new("Instructions", a => a.Instructions, TextWidth),
        new("Agent instructions", a => a.AgentInstructions, TextWidth, IsPrivate: true),
        new("Shared with assistants", a => a.IsAgentAccessible ? "Yes" : "No", NarrowWidth),
        new("Attachments", a => DescribeAttachments(a.Attachments), WideWidth),
        new("Created (UTC)", a => a.CreatedAt, MediumWidth),
        new("Created by", a => a.CreatedBy, MediumWidth),
        new("Updated (UTC)", a => a.UpdatedAt, MediumWidth),
        new("Updated by", a => a.UpdatedBy, MediumWidth),
        new("Id", a => a.Id.ToString(), IdWidth),
    ];

    public static IReadOnlyList<ExportColumn<ExportedAsset>> For(bool includePrivate)
        => [.. All.Where(c => includePrivate || !c.IsPrivate)];

    private static string? DescribeAttachments(IReadOnlyList<ExportedAttachment> attachments)
        => attachments.Count == 0 ? null : string.Join("; ", attachments.Select(a => $"{a.FileName} ({a.Kind})"));
}
