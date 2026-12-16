using Sentium.Locus.Entities;
using Sentium.Locus.Features.Export;

namespace Sentium.Tests.Unit.Modules.Locus;

internal static class InventoryExportSamples
{
    public static readonly DateTimeOffset ExportedAt = new(2026, 12, 16, 9, 30, 0, TimeSpan.Zero);

    public static ExportedAsset Asset(
        string name = "Cordless drill",
        string? description = null,
        string? agentInstructions = null,
        IReadOnlyList<ExportedAttachment>? attachments = null)
    {
        return new ExportedAsset(
            Guid.Parse("0193f000-0000-7000-8000-000000000001"),
            name,
            "Tools",
            Guid.Parse("0193f000-0000-7000-8000-0000000000aa"),
            "Home › Garage",
            "Bosch",
            "GSR 18V",
            "SN-123",
            new DateOnly(2024, 3, 1),
            null,
            "2 years",
            description,
            null,
            agentInstructions,
            true,
            ["power tools", "diy"],
            attachments ?? [],
            ExportedAt,
            "alice",
            ExportedAt,
            "bob");
    }

    public static ExportedLocation Location(string? accessNotes = null)
    {
        return new ExportedLocation(
            Guid.Parse("0193f000-0000-7000-8000-0000000000aa"),
            null,
            "Garage",
            "Home › Garage",
            "Detached",
            accessNotes,
            ExportedAt,
            ExportedAt);
    }

    public static InventoryExportDocument Document(bool includePrivate, params ExportedAsset[] assets)
    {
        return new InventoryExportDocument(
            InventoryExportDocument.CurrentSchemaVersion,
            ExportedAt,
            "alice",
            includePrivate,
            [Location(includePrivate ? "Code 1234" : null)],
            assets);
    }

    public static ExportedAttachment Manual()
        => new("manual.pdf", AttachmentKind.Manual, "application/pdf", 2048, ExportedAt);
}
