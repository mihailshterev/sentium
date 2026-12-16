namespace Sentium.Locus.Features.Export;

/// <summary>
/// One location as exported. <see cref="AccessNotes"/> is <see langword="null"/> unless the export
/// includes private fields.
/// </summary>
internal sealed record ExportedLocation(
    Guid Id,
    Guid? ParentId,
    string Name,
    string Path,
    string? Description,
    string? AccessNotes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
