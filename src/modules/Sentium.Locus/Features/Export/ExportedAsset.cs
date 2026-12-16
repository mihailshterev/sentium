namespace Sentium.Locus.Features.Export;

/// <summary>
/// One asset as exported. <see cref="AgentInstructions"/> is <see langword="null"/> unless the export
/// includes private fields.
/// </summary>
internal sealed record ExportedAsset(
    Guid Id,
    string DisplayName,
    string? Category,
    Guid LocationId,
    string LocationPath,
    string? Manufacturer,
    string? ModelNumber,
    string? SerialNumber,
    DateOnly? PurchaseDate,
    DateOnly? LastServicedDate,
    string? WarrantyInfo,
    string? PhysicalDescription,
    string? Instructions,
    string? AgentInstructions,
    bool IsAgentAccessible,
    IReadOnlyList<string> Tags,
    IReadOnlyList<ExportedAttachment> Attachments,
    DateTimeOffset CreatedAt,
    string? CreatedBy,
    DateTimeOffset UpdatedAt,
    string? UpdatedBy);
