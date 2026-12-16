using System.Globalization;
using System.Text;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;

namespace Sentium.Locus.Features.Export;

/// <summary>
/// Excel workbook with an Assets and a Locations sheet, each with a frozen bold header row and an
/// AutoFilter. Text goes in as inline strings, so cells are never evaluated as formulas. Dates are real
/// date cells, so they sort and filter as dates.
/// </summary>
internal sealed class XlsxInventoryExportWriter : IInventoryExportWriter
{
    private const string AssetsSheetName = "Assets";
    private const string LocationsSheetName = "Locations";
    private const string FilterDatabaseName = "_xlnm._FilterDatabase";

    // Indexes into the CellFormats built by CreateStylesheet.
    private const uint HeaderStyle = 1;
    private const uint DateStyle = 2;
    private const uint DateTimeStyle = 3;

    // Built-in number formats; Excel renders them in the reader's locale.
    private const uint ShortDateFormatId = 14;
    private const uint DateTimeFormatId = 22;

    public ExportFormat Format => ExportFormat.Xlsx;

    public string ContentType => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public string FileExtension => "xlsx";

    public Task WriteAsync(InventoryExportDocument document, Stream output, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(output);

        using var spreadsheet = SpreadsheetDocument.Create(output, SpreadsheetDocumentType.Workbook);
        var workbookPart = spreadsheet.AddWorkbookPart();
        workbookPart.Workbook = new Workbook();
        workbookPart.AddNewPart<WorkbookStylesPart>().Stylesheet = CreateStylesheet();

        var sheets = workbookPart.Workbook.AppendChild(new Sheets());
        var definedNames = new DefinedNames();

        AddSheet(workbookPart, sheets, definedNames, AssetsSheetName,
            AssetExportColumns.For(document.IncludesPrivateFields), document.Assets, ct);
        AddSheet(workbookPart, sheets, definedNames, LocationsSheetName,
            LocationExportColumns.For(document.IncludesPrivateFields), document.Locations, ct);

        workbookPart.Workbook.AppendChild(definedNames);
        workbookPart.Workbook.Save();
        return Task.CompletedTask;
    }

    internal static string ColumnName(int index)
    {
        var name = new StringBuilder();
        for (var remaining = index + 1; remaining > 0; remaining = (remaining - 1) / 26)
        {
            name.Insert(0, (char)('A' + ((remaining - 1) % 26)));
        }

        return name.ToString();
    }

    /// <summary>
    /// Drops characters XML 1.0 cannot carry (most control characters, unpaired surrogates); the writer
    /// would otherwise throw on them.
    /// </summary>
    internal static string StripInvalidXmlChars(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var builder = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (XmlConvert.IsXmlChar(c))
            {
                builder.Append(c);
            }
            else if (i + 1 < text.Length && XmlConvert.IsXmlSurrogatePair(text[i + 1], c))
            {
                builder.Append(c).Append(text[i + 1]);
                i++;
            }
        }

        return builder.ToString();
    }

    private static void AddSheet<T>(
        WorkbookPart workbookPart,
        Sheets sheets,
        DefinedNames definedNames,
        string name,
        IReadOnlyList<ExportColumn<T>> columns,
        IReadOnlyList<T> items,
        CancellationToken ct)
    {
        var sheetIndex = sheets.ChildElements.Count;
        var worksheetPart = workbookPart.AddNewPart<WorksheetPart>();
        var sheetData = new SheetData();

        sheetData.AppendChild(CreateRow(1, columns.Select(c => (object?)c.Header).ToList(), HeaderStyle));
        for (var i = 0; i < items.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var item = items[i];
            sheetData.AppendChild(CreateRow((uint)i + 2, columns.Select(c => c.Value(item)).ToList(), styleIndex: null));
        }

        var range = $"A1:{ColumnName(columns.Count - 1)}{items.Count + 1}";

        worksheetPart.Worksheet = new Worksheet(
            CreateFrozenHeaderView(isFirstSheet: sheetIndex == 0),
            new Columns(columns.Select((c, i) => new Column
            {
                Min = (uint)i + 1,
                Max = (uint)i + 1,
                Width = c.Width,
                CustomWidth = true
            })),
            sheetData,
            new AutoFilter { Reference = range });

        sheets.AppendChild(new Sheet
        {
            Id = workbookPart.GetIdOfPart(worksheetPart),
            SheetId = (uint)sheetIndex + 1,
            Name = name
        });

        // Excel keeps an AutoFilter's range in this hidden name; without it some readers drop the filter.
        definedNames.AppendChild(new DefinedName($"'{name}'!{AbsoluteRange(columns.Count, items.Count + 1)}")
        {
            Name = FilterDatabaseName,
            LocalSheetId = (uint)sheetIndex,
            Hidden = true
        });
    }

    private static SheetViews CreateFrozenHeaderView(bool isFirstSheet)
    {
        var pane = new Pane
        {
            VerticalSplit = 1D,
            TopLeftCell = "A2",
            ActivePane = PaneValues.BottomLeft,
            State = PaneStateValues.Frozen
        };

        return new SheetViews(new SheetView(pane) { TabSelected = isFirstSheet, WorkbookViewId = 0U });
    }

    private static Row CreateRow(uint rowIndex, IReadOnlyList<object?> values, uint? styleIndex)
    {
        var row = new Row { RowIndex = rowIndex };

        for (var i = 0; i < values.Count; i++)
        {
            if (CreateCell(values[i]) is not { } cell)
            {
                continue;
            }

            cell.CellReference = $"{ColumnName(i)}{rowIndex}";
            if (styleIndex is { } style)
            {
                cell.StyleIndex = style;
            }

            row.AppendChild(cell);
        }

        return row;
    }

    private static Cell? CreateCell(object? value)
    {
        return value switch
        {
            null => null,
            DateOnly date => new Cell
            {
                CellValue = new CellValue(date.ToDateTime(TimeOnly.MinValue).ToOADate()),
                StyleIndex = DateStyle
            },
            DateTimeOffset time => new Cell
            {
                CellValue = new CellValue(time.UtcDateTime.ToOADate()),
                StyleIndex = DateTimeStyle
            },
            _ => CreateTextCell(Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty)
        };
    }

    private static Cell CreateTextCell(string text)
    {
        var content = new Text(StripInvalidXmlChars(text)) { Space = SpaceProcessingModeValues.Preserve };
        return new Cell { DataType = CellValues.InlineString, InlineString = new InlineString(content) };
    }

    private static string AbsoluteRange(int columnCount, int rowCount)
        => $"$A$1:${ColumnName(columnCount - 1)}${rowCount}";

    private static Stylesheet CreateStylesheet()
    {
        return new Stylesheet(
            new Fonts(
                new Font(),
                new Font(new Bold())),
            new Fills(
                new Fill(new PatternFill { PatternType = PatternValues.None }),
                new Fill(new PatternFill { PatternType = PatternValues.Gray125 })),
            new Borders(new Border()),
            new CellStyleFormats(new CellFormat()),
            new CellFormats(
                new CellFormat(),
                new CellFormat { FontId = 1, ApplyFont = true },
                new CellFormat { NumberFormatId = ShortDateFormatId, ApplyNumberFormat = true },
                new CellFormat { NumberFormatId = DateTimeFormatId, ApplyNumberFormat = true }));
    }
}
