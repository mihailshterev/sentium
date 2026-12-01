using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Maps;
using Sentium.Tests.Unit.Modules.Orbis;
using Xunit;

namespace Sentium.Tests.Integration.Modules.Orbis;

/// <summary>
/// Map archives in the library's maps folder are listed from their PMTiles header and served by byte range, the way
/// the portal's renderer reads them; anything that is not a plain .pmtiles name is refused. Their place names are
/// indexed so the map can be searched by the local or the English name.
/// </summary>
public sealed class OrbisMapTests(OrbisWebApplicationFactory factory) : IClassFixture<OrbisWebApplicationFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Maps_AreListedFromTheirHeaderAndServedByRange()
    {
        var folder = Directory.CreateDirectory(Path.Combine(factory.LibraryPath, "maps"));
        var bytes = Header(maxZoom: 12);
        await File.WriteAllBytesAsync(Path.Combine(folder.FullName, "sofia.pmtiles"), bytes, Ct);
        await File.WriteAllTextAsync(Path.Combine(folder.FullName, "notes.pmtiles"), "not a map", Ct);

        using var client = factory.CreateClient();
        var map = Assert.Single((await client.GetFromJsonAsync<List<MapFileDto>>("/api/orbis/maps", Ct))!);
        Assert.Equal("sofia", map.Name);
        Assert.Equal(PmTilesTileType.Mvt, map.TileType);
        Assert.Equal(12, map.MaxZoom);
        Assert.Equal([23.2, 42.62, 23.45, 42.75], map.Bounds);
        Assert.Equal("/api/orbis/maps/sofia.pmtiles", map.Url);

        using var request = new HttpRequestMessage(HttpMethod.Get, map.Url);
        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 6);
        using var response = await client.SendAsync(request, Ct);
        Assert.Equal(HttpStatusCode.PartialContent, response.StatusCode);
        Assert.Equal("PMTiles", Encoding.ASCII.GetString(await response.Content.ReadAsByteArrayAsync(Ct)));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/orbis/maps/..%2Flibrary.xml", Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/orbis/maps/missing.pmtiles", Ct)).StatusCode);
    }

    [Fact]
    public async Task Places_AreReadFromTheMapAndFoundByEitherName()
    {
        const string fileName = "bulgaria-test.pmtiles";
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(factory.LibraryPath, "maps")).FullName, fileName);
        await File.WriteAllBytesAsync(path, new TestMapBuilder { UseLeafDirectory = true }
            .AddPlace(5, 17, 11, "България", "country", "Bulgaria")
            .AddPlace(12, 2313, 1510, "София", "locality", "Sofia", "city", 13, tileX: 1024, tileY: 1024)
            .AddPlace(13, 4626, 3020, "София", "locality", "Sofia", "city", 13)
            .AddPlace(13, 4626, 3020, "Лозенец", "neighbourhood", "Lozenets", tileX: 1000, tileY: 3000)
            .AddPlace(13, 4700, 3000, "Свети Влас", "locality", "Sveti Vlas", "village", 6)
            .AddPlace(14, 9253, 6041, "Hidden", "neighbourhood")
            .Build(), Ct);

        await IndexMapsAsync();

        using var client = factory.CreateClient();
        var map = (await client.GetFromJsonAsync<List<MapFileDto>>("/api/orbis/maps", Ct))!.Single(m => m.FileName == fileName);
        Assert.Equal(MapPlaceIndexState.Completed, map.PlaceIndex);
        Assert.Equal(4, map.PlaceCount);

        var sofia = (await FindAsync(client, "sof", fileName))[0];
        Assert.Equal(("Sofia", "София", "locality", "city", 11), (sofia.Title, sofia.LocalName, sofia.Kind, sofia.KindDetail, sofia.Zoom));
        Assert.InRange(sofia.Latitude, 42.6, 42.8);
        Assert.Null(sofia.Link);

        Assert.Equal("Sofia", (await FindAsync(client, "СОФ", fileName))[0].Title);
        Assert.Equal("Sveti Vlas", Assert.Single(await FindAsync(client, "vlas", fileName)).Title);
        Assert.Equal(5, (await FindAsync(client, "bulgaria", fileName))[0].Zoom);
        Assert.Empty(await FindAsync(client, "hidden", fileName));

        File.Delete(path);
        await IndexMapsAsync();
        Assert.Empty(await FindAsync(client, "sof", fileName));
    }

    private static async Task<List<PlaceDto>> FindAsync(HttpClient client, string q, string map)
        => (await client.GetFromJsonAsync<List<PlaceDto>>($"/api/orbis/places?q={Uri.EscapeDataString(q)}&map={Uri.EscapeDataString(map)}", Ct))!;

    private async Task IndexMapsAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var indexer = scope.ServiceProvider.GetRequiredService<MapPlaceIndexer>();
        while (await indexer.IndexNextAsync(Ct))
        {
        }
    }

    private static byte[] Header(int maxZoom)
    {
        var bytes = new byte[PmTilesHeader.Size + 16];
        Encoding.ASCII.GetBytes("PMTiles").CopyTo(bytes, 0);
        bytes[7] = 3;
        bytes[98] = 2;
        bytes[99] = 1;
        bytes[100] = 0;
        bytes[101] = (byte)maxZoom;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(102), 232_000_000);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(106), 426_200_000);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(110), 234_500_000);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(114), 427_500_000);
        bytes[118] = 10;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(119), 233_200_000);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(123), 426_900_000);
        return bytes;
    }
}
