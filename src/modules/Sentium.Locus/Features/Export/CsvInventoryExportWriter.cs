using System.Buffers;
using System.Globalization;
using System.Text;

namespace Sentium.Locus.Features.Export;

/// <summary>
/// RFC 4180 CSV of the assets (CSV has one table, so no locations). UTF-8 with a byte-order mark, because
/// Excel only detects UTF-8 by its BOM and would otherwise garble non-Latin text.
/// </summary>
internal sealed class CsvInventoryExportWriter : IInventoryExportWriter
{
    private const char Separator = ',';
    private const char Quote = '"';
    private const string LineEnding = "\r\n";
    private const string DateFormat = "yyyy-MM-dd";
    private const string DateTimeFormat = "yyyy-MM-dd HH:mm:ss";

    private static readonly UTF8Encoding Utf8WithBom = new(encoderShouldEmitUTF8Identifier: true);
    private static readonly SearchValues<char> CharsNeedingQuotes = SearchValues.Create(",\"\r\n");

    /// <summary>
    /// A spreadsheet opening the file would treat a cell starting with one of these as a formula, so such
    /// values get a leading apostrophe (the OWASP CSV-injection mitigation).
    /// </summary>
    private static readonly SearchValues<char> FormulaTriggers = SearchValues.Create("=+-@\t\r");

    public ExportFormat Format => ExportFormat.Csv;

    public string ContentType => "text/csv; charset=utf-8";

    public string FileExtension => "csv";

    public async Task WriteAsync(InventoryExportDocument document, Stream output, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(output);

        var columns = AssetExportColumns.For(document.IncludesPrivateFields);
        await using var writer = new StreamWriter(output, Utf8WithBom, bufferSize: -1, leaveOpen: true);
        var line = new StringBuilder();

        AppendRow(line, columns.Select(c => c.Header));
        await writer.WriteAsync(line, ct);

        foreach (var asset in document.Assets)
        {
            line.Clear();
            AppendRow(line, columns.Select(c => FormatValue(c.Value(asset))));
            await writer.WriteAsync(line, ct);
        }
    }

    internal static string Escape(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length > 0 && FormulaTriggers.Contains(value[0]))
        {
            value = "'" + value;
        }

        return value.AsSpan().ContainsAny(CharsNeedingQuotes)
            ? $"{Quote}{value.Replace("\"", "\"\"", StringComparison.Ordinal)}{Quote}"
            : value;
    }

    private static void AppendRow(StringBuilder line, IEnumerable<string> values)
    {
        var first = true;
        foreach (var value in values)
        {
            if (!first)
            {
                line.Append(Separator);
            }

            line.Append(Escape(value));
            first = false;
        }

        line.Append(LineEnding);
    }

    private static string FormatValue(object? value)
    {
        return value switch
        {
            null => string.Empty,
            DateOnly date => date.ToString(DateFormat, CultureInfo.InvariantCulture),
            DateTimeOffset time => time.UtcDateTime.ToString(DateTimeFormat, CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty
        };
    }
}
