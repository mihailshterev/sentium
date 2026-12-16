using System.Text.Json;
using System.Text.Json.Serialization;

namespace Sentium.Locus.Features.Export;

internal sealed class JsonInventoryExportWriter : IInventoryExportWriter
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public ExportFormat Format => ExportFormat.Json;

    public string ContentType => "application/json";

    public string FileExtension => "json";

    public Task WriteAsync(InventoryExportDocument document, Stream output, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(output);

        return JsonSerializer.SerializeAsync(output, document, Options, ct);
    }
}
