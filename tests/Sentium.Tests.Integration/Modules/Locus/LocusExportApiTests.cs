using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Sentium.Locus.Features.Assets;
using Sentium.Locus.Features.Locations;
using Xunit;

namespace Sentium.Tests.Integration.Modules.Locus;

public sealed class LocusExportApiTests(LocusApiFactory factory) : IClassFixture<LocusApiFactory>
{
    private const string AccessNotes = "Key under the blue pot";
    private const string AgentInstructions = "Only lend to family";

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D, 0x49, 0x48, 0x44, 0x52];

    private readonly HttpClient _client = factory.CreateClient();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<HttpResponseMessage> ExportAsync(string query) => _client.GetAsync($"/api/locus/export?{query}", Ct);

    private async Task<(LocationDto Home, LocationDto Garage, AssetDto Drill, AssetDto Kettle)> SeedAsync(string tag)
    {
        var home = await _client.CreateLocationAsync(LocusApi.Unique("Home"), ct: Ct);
        var garageResponse = await _client.PostAsJsonAsync(
            "/api/locus/locations", new SaveLocationRequest("Garage", "Detached", AccessNotes, home.Id), Ct);
        garageResponse.EnsureSuccessStatusCode();
        var garage = (await garageResponse.Content.ReadFromJsonAsync<LocationDto>(Ct))!;
        var kitchen = await _client.CreateLocationAsync("Kitchen", home.Id, Ct);

        var drill = await _client.CreateAssetAsync(new SaveAssetRequest("Cordless drill", garage.Id, Category: "Tools",
            PurchaseDate: new DateOnly(2024, 3, 1), IsAgentAccessible: false, AgentInstructions: AgentInstructions, Tags: [tag]), Ct);
        var kettle = await _client.CreateAssetAsync(new SaveAssetRequest("Kettle", kitchen.Id, IsAgentAccessible: false), Ct);

        return (home, garage, drill, kettle);
    }

    private async Task UploadManualAsync(Guid assetId)
    {
        using var form = new MultipartFormDataContent();
        using var file = new ByteArrayContent(PngBytes);
        using var kind = new StringContent("Manual");
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "manual.png");
        form.Add(kind, "kind");
        (await _client.PostAsync($"/api/locus/assets/{assetId}/attachments", form, Ct)).EnsureSuccessStatusCode();
    }

    private static List<string> RowText(Worksheet worksheet, int rowIndex)
    {
        var row = worksheet.Descendants<Row>().Single(r => r.RowIndex! == (uint)rowIndex);
        return [.. row.Elements<Cell>().Select(c => c.InlineString?.InnerText ?? c.CellValue?.Text ?? string.Empty)];
    }

    private static Worksheet Sheet(SpreadsheetDocument spreadsheet, string name)
    {
        var workbookPart = spreadsheet.WorkbookPart!;
        var sheet = workbookPart.Workbook!.Sheets!.Elements<Sheet>().Single(s => s.Name == name);
        return ((WorksheetPart)workbookPart.GetPartById(sheet.Id!)).Worksheet!;
    }

    [Fact]
    public async Task Xlsx_HoldsOnlyTheFilteredSubtree_AsANamedDownload()
    {
        var (home, garage, _, _) = await SeedAsync(LocusApi.Unique("tag"));

        var response = await ExportAsync($"locationId={home.Id}&format=xlsx");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", response.Content.Headers.ContentType!.MediaType);
        Assert.Matches(@"^inventory-\d{4}-\d{2}-\d{2}\.xlsx$", response.Content.Headers.ContentDisposition!.FileName!.Trim('"'));

        await using var stream = new MemoryStream(await response.Content.ReadAsByteArrayAsync(Ct));
        using var spreadsheet = SpreadsheetDocument.Open(stream, isEditable: false);
        var assets = Sheet(spreadsheet, "Assets");
        var locations = Sheet(spreadsheet, "Locations");

        // header + drill + kettle, sorted by name
        Assert.Equal(3, assets.Descendants<Row>().Count());
        Assert.Equal("Cordless drill", RowText(assets, 2)[0]);
        Assert.Equal("Kettle", RowText(assets, 3)[0]);
        Assert.Equal($"{home.Name} › Garage", RowText(assets, 2)[2]);

        // header + home, garage, kitchen; access notes are private by default
        Assert.Equal(4, locations.Descendants<Row>().Count());
        Assert.DoesNotContain("Access notes", RowText(locations, 1));
        Assert.DoesNotContain(locations.Descendants<Cell>(), c => c.InnerText.Contains(AccessNotes, StringComparison.Ordinal));
        Assert.Contains(locations.Descendants<Cell>(), c => c.InnerText == garage.Id.ToString());
    }

    [Fact]
    public async Task Xlsx_WithIncludePrivate_HoldsAccessNotesAndAgentInstructions()
    {
        var (home, _, _, _) = await SeedAsync(LocusApi.Unique("tag"));

        var response = await ExportAsync($"locationId={home.Id}&format=xlsx&includePrivate=true");

        response.EnsureSuccessStatusCode();
        await using var stream = new MemoryStream(await response.Content.ReadAsByteArrayAsync(Ct));
        using var spreadsheet = SpreadsheetDocument.Open(stream, isEditable: false);
        Assert.Contains(Sheet(spreadsheet, "Assets").Descendants<Cell>(), c => c.InnerText == AgentInstructions);
        Assert.Contains(Sheet(spreadsheet, "Locations").Descendants<Cell>(), c => c.InnerText == AccessNotes);
    }

    [Fact]
    public async Task Csv_FollowsTheTagFilter_AndHidesPrivateColumnsByDefault()
    {
        var tag = LocusApi.Unique("tag").ToLowerInvariant();
        await SeedAsync(tag);

        var response = await ExportAsync($"tag={tag}&format=csv");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType!.MediaType);
        var lines = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync(Ct))
            .TrimStart('\uFEFF')
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(2, lines.Length);
        Assert.StartsWith("Cordless drill,Tools,", lines[1], StringComparison.Ordinal);
        Assert.DoesNotContain("Agent instructions", lines[0], StringComparison.Ordinal);
        Assert.DoesNotContain(AgentInstructions, lines[1], StringComparison.Ordinal);

        var withPrivate = await (await ExportAsync($"tag={tag}&format=csv&includePrivate=true")).Content.ReadAsStringAsync(Ct);
        Assert.Contains(AgentInstructions, withPrivate, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Json_CarriesAttachmentMetadata_AndPrivateFieldsOnlyOnRequest()
    {
        var (_, garage, drill, _) = await SeedAsync(LocusApi.Unique("tag"));
        await UploadManualAsync(drill.Id);

        using var standard = JsonDocument.Parse(await _client.GetStringAsync($"/api/locus/export?locationId={garage.Id}&format=json", Ct));
        var root = standard.RootElement;
        var asset = Assert.Single(root.GetProperty("assets").EnumerateArray());
        var location = Assert.Single(root.GetProperty("locations").EnumerateArray());

        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("TestUser", root.GetProperty("exportedBy").GetString());
        Assert.Equal(JsonValueKind.Null, asset.GetProperty("agentInstructions").ValueKind);
        Assert.Equal(JsonValueKind.Null, location.GetProperty("accessNotes").ValueKind);
        var attachment = Assert.Single(asset.GetProperty("attachments").EnumerateArray());
        Assert.Equal("manual.png", attachment.GetProperty("fileName").GetString());
        Assert.Equal("Manual", attachment.GetProperty("kind").GetString());

        using var withPrivate = JsonDocument.Parse(await _client.GetStringAsync(
            $"/api/locus/export?locationId={garage.Id}&format=json&includePrivate=true", Ct));
        Assert.True(withPrivate.RootElement.GetProperty("includesPrivateFields").GetBoolean());
        Assert.Equal(AgentInstructions, withPrivate.RootElement.GetProperty("assets")[0].GetProperty("agentInstructions").GetString());
        Assert.Equal(AccessNotes, withPrivate.RootElement.GetProperty("locations")[0].GetProperty("accessNotes").GetString());
    }

    [Theory]
    [InlineData("format=pdf")]
    [InlineData("format=7")]
    public async Task UnknownFormat_Returns400(string query)
    {
        var response = await ExportAsync(query);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task InvalidFilters_Return400()
    {
        var response = await ExportAsync($"q={new string('x', 201)}&format=csv");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
