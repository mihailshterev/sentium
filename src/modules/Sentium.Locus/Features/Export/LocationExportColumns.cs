namespace Sentium.Locus.Features.Export;

internal static class LocationExportColumns
{
    private const double MediumWidth = 20;
    private const double WideWidth = 40;
    private const double IdWidth = 38;

    public static IReadOnlyList<ExportColumn<ExportedLocation>> All { get; } =
    [
        new("Path", l => l.Path, WideWidth),
        new("Name", l => l.Name, MediumWidth),
        new("Description", l => l.Description, WideWidth),
        new("Access notes", l => l.AccessNotes, WideWidth, IsPrivate: true),
        new("Created (UTC)", l => l.CreatedAt, MediumWidth),
        new("Updated (UTC)", l => l.UpdatedAt, MediumWidth),
        new("Id", l => l.Id.ToString(), IdWidth),
        new("Parent id", l => l.ParentId?.ToString(), IdWidth),
    ];

    public static IReadOnlyList<ExportColumn<ExportedLocation>> For(bool includePrivate)
        => [.. All.Where(c => includePrivate || !c.IsPrivate)];
}
