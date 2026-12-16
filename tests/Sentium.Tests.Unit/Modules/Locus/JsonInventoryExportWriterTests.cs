using System.Text.Json;
using Sentium.Locus.Features.Export;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Locus;

public sealed class JsonInventoryExportWriterTests
{
    [Fact]
    public async Task Document_IsCamelCased_WithVersionStringEnumsAndAttachments()
    {
        var asset = InventoryExportSamples.Asset(attachments: [InventoryExportSamples.Manual()]);
        using var output = new MemoryStream();

        await new JsonInventoryExportWriter().WriteAsync(InventoryExportSamples.Document(false, asset), output, TestContext.Current.CancellationToken);

        using var json = JsonDocument.Parse(output.ToArray());
        var root = json.RootElement;
        Assert.Equal(InventoryExportDocument.CurrentSchemaVersion, root.GetProperty("schemaVersion").GetInt32());
        Assert.False(root.GetProperty("includesPrivateFields").GetBoolean());

        var exported = root.GetProperty("assets")[0];
        Assert.Equal("Cordless drill", exported.GetProperty("displayName").GetString());
        Assert.Equal("2024-03-01", exported.GetProperty("purchaseDate").GetString());
        Assert.Equal(JsonValueKind.Null, exported.GetProperty("agentInstructions").ValueKind);
        Assert.Equal("Manual", exported.GetProperty("attachments")[0].GetProperty("kind").GetString());

        Assert.Equal(JsonValueKind.Null, root.GetProperty("locations")[0].GetProperty("accessNotes").ValueKind);
    }
}
