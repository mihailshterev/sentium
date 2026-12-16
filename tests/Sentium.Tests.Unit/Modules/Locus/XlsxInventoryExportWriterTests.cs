using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using DocumentFormat.OpenXml.Validation;
using Sentium.Locus.Features.Export;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Locus;

public sealed class XlsxInventoryExportWriterTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<MemoryStream> WriteAsync(InventoryExportDocument document)
    {
        var output = new MemoryStream();
        await new XlsxInventoryExportWriter().WriteAsync(document, output, Ct);
        output.Position = 0;
        return output;
    }

    private static Worksheet Sheet(SpreadsheetDocument spreadsheet, string name)
    {
        var workbookPart = spreadsheet.WorkbookPart!;
        var sheet = workbookPart.Workbook!.Sheets!.Elements<Sheet>().Single(s => s.Name == name);
        return ((WorksheetPart)workbookPart.GetPartById(sheet.Id!)).Worksheet!;
    }

    private static List<string> RowText(Worksheet worksheet, int rowIndex)
    {
        var row = worksheet.Descendants<Row>().Single(r => r.RowIndex! == (uint)rowIndex);
        return [.. row.Elements<Cell>().Select(c => c.InlineString?.InnerText ?? c.CellValue?.Text ?? string.Empty)];
    }

    private static Cell CellAt(Worksheet worksheet, string reference)
        => worksheet.Descendants<Cell>().Single(c => c.CellReference == reference);

    [Fact]
    public async Task Workbook_HasAssetsAndLocationsSheets_WithHeadersFrozenAndFiltered()
    {
        await using var stream = await WriteAsync(InventoryExportSamples.Document(false, InventoryExportSamples.Asset()));
        using var spreadsheet = SpreadsheetDocument.Open(stream, isEditable: false);

        var names = spreadsheet.WorkbookPart!.Workbook!.Sheets!.Elements<Sheet>().Select(s => s.Name!.Value).ToList();
        Assert.Equal(["Assets", "Locations"], names);

        var assets = Sheet(spreadsheet, "Assets");
        Assert.Equal(AssetExportColumns.For(false).Select(c => c.Header), RowText(assets, 1));
        Assert.Equal("Cordless drill", RowText(assets, 2)[0]);
        Assert.NotNull(assets.Descendants<AutoFilter>().SingleOrDefault());
        Assert.Equal(PaneStateValues.Frozen, assets.Descendants<Pane>().Single().State!.Value);
    }

    [Fact]
    public async Task Workbook_PassesOpenXmlSchemaValidation()
    {
        var asset = InventoryExportSamples.Asset(agentInstructions: "Lend only to Sam", attachments: [InventoryExportSamples.Manual()]);
        await using var stream = await WriteAsync(InventoryExportSamples.Document(true, asset));
        using var spreadsheet = SpreadsheetDocument.Open(stream, isEditable: false);

        var errors = new OpenXmlValidator(FileFormatVersions.Microsoft365).Validate(spreadsheet, Ct)
            .Select(e => $"{e.Path?.XPath}: {e.Description}")
            .ToList();

        Assert.Empty(errors);
    }

    [Fact]
    public async Task Dates_AreNumericCells_WithADateStyle()
    {
        await using var stream = await WriteAsync(InventoryExportSamples.Document(false, InventoryExportSamples.Asset()));
        using var spreadsheet = SpreadsheetDocument.Open(stream, isEditable: false);
        var assets = Sheet(spreadsheet, "Assets");

        var purchaseColumn = AssetExportColumns.For(false).ToList().FindIndex(c => c.Header == "Purchase date");
        var cell = CellAt(assets, $"{XlsxInventoryExportWriter.ColumnName(purchaseColumn)}2");

        Assert.Null(cell.DataType);
        Assert.Equal(new DateTime(2024, 3, 1).ToOADate(), double.Parse(cell.CellValue!.Text, System.Globalization.CultureInfo.InvariantCulture));
        var format = spreadsheet.WorkbookPart!.WorkbookStylesPart!.Stylesheet!.CellFormats!.Elements<CellFormat>().ElementAt((int)cell.StyleIndex!.Value);
        Assert.Equal(14u, format.NumberFormatId!.Value);
    }

    [Fact]
    public async Task PrivateColumns_AppearOnlyWhenRequested()
    {
        var asset = InventoryExportSamples.Asset(agentInstructions: "Lend only to Sam");

        await using var withoutStream = await WriteAsync(InventoryExportSamples.Document(false, asset));
        using var without = SpreadsheetDocument.Open(withoutStream, isEditable: false);
        Assert.DoesNotContain("Agent instructions", RowText(Sheet(without, "Assets"), 1));
        Assert.DoesNotContain("Access notes", RowText(Sheet(without, "Locations"), 1));

        await using var withStream = await WriteAsync(InventoryExportSamples.Document(true, asset));
        using var with = SpreadsheetDocument.Open(withStream, isEditable: false);
        Assert.Contains("Lend only to Sam", RowText(Sheet(with, "Assets"), 2));
        Assert.Contains("Code 1234", RowText(Sheet(with, "Locations"), 2));
    }

    [Fact]
    public async Task ControlCharacters_AreStripped_SoTheWorkbookStaysValid()
    {
        var asset = InventoryExportSamples.Asset("Drill\u0001 \U0001F527", description: "bad\u0008char");

        await using var stream = await WriteAsync(InventoryExportSamples.Document(false, asset));
        using var spreadsheet = SpreadsheetDocument.Open(stream, isEditable: false);

        var row = RowText(Sheet(spreadsheet, "Assets"), 2);
        Assert.Equal("Drill \U0001F527", row[0]);
        Assert.Contains("badchar", row);
    }

    [Theory]
    [InlineData(0, "A")]
    [InlineData(25, "Z")]
    [InlineData(26, "AA")]
    [InlineData(51, "AZ")]
    [InlineData(52, "BA")]
    public void ColumnName_UsesSpreadsheetLetters(int index, string expected)
        => Assert.Equal(expected, XlsxInventoryExportWriter.ColumnName(index));
}
