namespace Sentium.Locus.Features.Export;

/// <summary>
/// Renders an <see cref="InventoryExportDocument"/> in one file format. Writers are stateless singletons
/// and leave <c>output</c> open.
/// </summary>
internal interface IInventoryExportWriter
{
    ExportFormat Format { get; }

    string ContentType { get; }

    /// <summary>
    /// File extension without the leading dot.
    /// </summary>
    string FileExtension { get; }

    Task WriteAsync(InventoryExportDocument document, Stream output, CancellationToken ct = default);
}
