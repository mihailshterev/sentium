using Sentium.Orbis.Features.Maps;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Orbis;

public sealed class MapPlaceTests
{
    [Theory]
    [InlineData(0UL, 0, 0, 0)]
    [InlineData(1UL, 1, 0, 0)]
    [InlineData(2UL, 1, 0, 1)]
    [InlineData(3UL, 1, 1, 1)]
    [InlineData(4UL, 1, 1, 0)]
    [InlineData(5UL, 2, 0, 0)]
    public void TileIds_FollowZoomThenHilbertOrder(ulong tileId, int z, int x, int y)
    {
        Assert.Equal((z, x, y), PmTilesArchive.ToZxy(tileId));
    }

    [Fact]
    public void TileIds_RoundTripOnDeepZooms()
    {
        foreach (var (z, x, y) in new[] { (13, 4626, 3020), (15, 18527, 11958), (7, 0, 127) })
        {
            Assert.Equal((z, x, y), PmTilesArchive.ToZxy(TestMapBuilder.TileId(z, x, y)));
        }

        Assert.Equal(5UL, PmTilesArchive.FirstTileId(2));
    }

    [Fact]
    public void Places_AreReadFromThePlacesLayerOnly()
    {
        var tile = TestMapBuilder.Tile(
        [
            new("София", "Sofia", "locality", "city", 13, 100, 4000),
            new("Витоша", null, "neighbourhood", null, 0, 2048, 2048),
        ]);

        var places = VectorTilePlaces.Read(tile);

        Assert.Equal(2, places.Count);
        Assert.Equal(new TilePlace("София", "Sofia", "locality", "city", 13, null, 100, 4000, 4096), places[0]);
        Assert.Equal("neighbourhood", places[1].Kind);
        Assert.Null(places[1].NameEn);
    }

    [Fact]
    public void ADamagedTile_IsReportedAsAFormatError()
    {
        var tile = TestMapBuilder.Tile([new("Sofia", null, "locality", null, 0, 1, 1)]);

        Assert.Throws<PmTilesFormatException>(() => VectorTilePlaces.Read(tile.AsSpan(0, tile.Length - 3)));
    }

    [Fact]
    public void TilePoints_BecomeLatitudeAndLongitude()
    {
        var (latitude, longitude) = MapPlaceIndexer.ToLatLon(0, 0, 0, 0.5, 0.5);
        Assert.Equal(0, latitude, 6);
        Assert.Equal(0, longitude, 6);

        // Sofia's centre falls in tile 13/4626/3020.
        var (lat, lon) = MapPlaceIndexer.ToLatLon(13, 4626, 3020, 0.5, 0.5);
        Assert.InRange(lat, 42.6, 42.8);
        Assert.InRange(lon, 23.2, 23.5);
    }

    [Theory]
    [InlineData("Veliko Tarnovo", "veliko tarnovo")]
    [InlineData("VELIKO-TĂRNOVO", "veliko tarnovo")]
    [InlineData("  Велико  Търново ", "велико търново")]
    [InlineData("Šumen", "sumen")]
    [InlineData("!!!", "")]
    public void Names_AreComparedWithoutCaseAccentsOrPunctuation(string name, string expected)
    {
        Assert.Equal(expected, PlaceNames.Normalize(name));
    }

    [Fact]
    public void SearchText_StartsEveryWordOfBothNamesWithASpace()
    {
        Assert.Equal(" велико търново veliko tarnovo", PlaceNames.SearchText("Велико Търново", "Veliko Tarnovo"));
        Assert.Equal(" sofia", PlaceNames.SearchText("Sofia", "Sofia"));
    }

    [Fact]
    public async Task Archives_AreWalkedInTileOrderThroughLeafDirectories()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.pmtiles");
        await File.WriteAllBytesAsync(path, new TestMapBuilder { UseLeafDirectory = true }
            .AddPlace(14, 9253, 6041, "Lozenets", "neighbourhood")
            .AddPlace(5, 17, 11, "България", "country", "Bulgaria")
            .AddPlace(13, 4626, 3020, "София", "locality", "Sofia", "city", 13)
            .Build(), TestContext.Current.CancellationToken);

        try
        {
            using var archive = PmTilesArchive.Open(path);
            var entries = new List<PmTilesEntry>();
            await foreach (var entry in archive.EntriesAsync(PmTilesArchive.FirstTileId(14), TestContext.Current.CancellationToken))
            {
                entries.Add(entry);
            }

            Assert.Equal([5, 13], entries.Select(e => PmTilesArchive.ToZxy(e.TileId).Z));
            var tile = await archive.ReadTileAsync(entries[1], TestContext.Current.CancellationToken);
            Assert.Equal("София", Assert.Single(VectorTilePlaces.Read(tile)).Name);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void AFileThatIsNotAnArchive_IsRefused()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "not a map");
            Assert.Throws<PmTilesFormatException>(() => PmTilesArchive.Open(path));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
