using System.Text.Json.Serialization;

namespace Sentium.Locus.Features.Export;

[JsonConverter(typeof(JsonStringEnumConverter<ExportFormat>))]
internal enum ExportFormat
{
    Xlsx,
    Csv,
    Json
}
