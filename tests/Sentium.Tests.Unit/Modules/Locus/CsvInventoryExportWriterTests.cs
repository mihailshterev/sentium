using System.Text;
using Sentium.Locus.Features.Export;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Locus;

public sealed class CsvInventoryExportWriterTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<byte[]> WriteAsync(InventoryExportDocument document)
    {
        using var output = new MemoryStream();
        await new CsvInventoryExportWriter().WriteAsync(document, output, Ct);
        return output.ToArray();
    }

    private static async Task<string[]> WriteLinesAsync(InventoryExportDocument document)
    {
        var text = Encoding.UTF8.GetString(await WriteAsync(document)).TrimStart('\uFEFF');
        return text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
    }

    [Fact]
    public async Task Output_StartsWithUtf8Bom_AndKeepsNonLatinText()
    {
        var bytes = await WriteAsync(InventoryExportSamples.Document(false, InventoryExportSamples.Asset("Бормашина")));

        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), bytes[..3]);
        Assert.Contains("Бормашина", Encoding.UTF8.GetString(bytes), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Rows_UseCrlf_IsoDates_AndJoinedTagsAndAttachments()
    {
        var asset = InventoryExportSamples.Asset(attachments: [InventoryExportSamples.Manual()]);

        var lines = await WriteLinesAsync(InventoryExportSamples.Document(false, asset));

        Assert.Equal(2, lines.Length);
        Assert.StartsWith("Name,Category,Location,", lines[0], StringComparison.Ordinal);
        Assert.Contains(",2024-03-01,", lines[1], StringComparison.Ordinal);
        Assert.Contains("\"power tools, diy\"", lines[1], StringComparison.Ordinal);
        Assert.Contains("manual.pdf (Manual)", lines[1], StringComparison.Ordinal);
        Assert.Contains("2026-12-16 09:30:00", lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task PrivateColumns_AreOmitted_UnlessRequested()
    {
        var asset = InventoryExportSamples.Asset(agentInstructions: "Lend only to Sam");

        var withoutPrivate = await WriteLinesAsync(InventoryExportSamples.Document(false, asset));
        var withPrivate = await WriteLinesAsync(InventoryExportSamples.Document(true, asset));

        Assert.DoesNotContain("Agent instructions", withoutPrivate[0], StringComparison.Ordinal);
        Assert.Contains("Agent instructions", withPrivate[0], StringComparison.Ordinal);
        Assert.Contains("Lend only to Sam", withPrivate[1], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    [InlineData("two\nlines", "\"two\nlines\"")]
    [InlineData("=SUM(A1)", "'=SUM(A1)")]
    [InlineData("+1", "'+1")]
    [InlineData("@cmd", "'@cmd")]
    [InlineData("-2,3", "\"'-2,3\"")]
    [InlineData("", "")]
    public void Escape_QuotesSeparatorsAndDefusesFormulas(string value, string expected)
        => Assert.Equal(expected, CsvInventoryExportWriter.Escape(value));
}
