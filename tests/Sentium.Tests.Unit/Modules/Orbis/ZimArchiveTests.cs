using System.Text;
using Sentium.Orbis.Features.Zim;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Orbis;

public sealed class ZimArchiveTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("orbis-zim-").FullName;

    [Fact]
    public void Open_ReadsHeaderAndFormatsTheUuidLikeKiwix()
    {
        using var archive = Open(new TestZimBuilder().Add('C', "Home", "<p>home</p>"));

        Assert.Equal("5198c709-7c5b-169d-2fba-b93695942782", archive.Header.Uuid.ToString());
        Assert.True(archive.Header.UsesNewNamespaceScheme);
        Assert.Equal('C', archive.ContentNamespace);
    }

    [Fact]
    public void Open_UsesTheArticleNamespaceOfOldArchives()
    {
        using var archive = Open(new TestZimBuilder { MinorVersion = 0 }.Add('A', "Home", "<p>home</p>"));

        Assert.False(archive.Header.UsesNewNamespaceScheme);
        Assert.Equal('A', archive.ContentNamespace);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadContent_ReadsCompressedAndUncompressedBlobs(bool extendedClusters)
    {
        using var archive = Open(new TestZimBuilder { ExtendedClusters = extendedClusters }
            .Add('C', "Alpha", "<p>alpha</p>")
            .Add('C', "Beta", "<p>beta</p>")
            .Add('C', "logo.png", [1, 2, 3, 4], "image/png", compressed: false)
            .Add('C', "photo.png", [5, 6], "image/png", compressed: false));

        Assert.Equal("<p>beta</p>", Text(archive, 'C', "Beta"));
        Assert.Equal("<p>alpha</p>", Text(archive, 'C', "Alpha"));
        Assert.Equal(new byte[] { 5, 6 }, archive.ReadContent(archive.FindEntry('C', "photo.png")!)!.Value.ToArray());
        Assert.Equal("image/png", archive.GetMimeType(archive.FindEntry('C', "logo.png")!));
    }

    [Fact]
    public void FindEntry_ComparesNamespaceFirstAndUtf8Bytes()
    {
        using var archive = Open(new TestZimBuilder()
            .Add('C', "Zürich", "<p>z</p>")
            .Add('C', "Zulu", "<p>u</p>")
            .AddMetadata("Title", "Test"));

        Assert.Equal("<p>z</p>", Text(archive, 'C', "Zürich"));
        Assert.Equal("<p>u</p>", Text(archive, 'C', "Zulu"));
        Assert.NotNull(archive.FindEntry('M', "Title"));
        Assert.Null(archive.FindEntry('C', "Title"));
        Assert.Null(archive.FindEntry('C', "Missing"));
    }

    [Fact]
    public void ReadContent_FollowsRedirects()
    {
        using var archive = Open(new TestZimBuilder()
            .Add('C', "Ray_Charles", "<p>ray</p>")
            .AddRedirect('C', "Ray", "Ray_Charles"));

        var redirect = archive.FindEntry('C', "Ray")!;

        Assert.Equal(ZimEntryKind.Redirect, redirect.Kind);
        Assert.Equal("Ray_Charles", archive.Resolve(redirect)!.Path);
        Assert.Equal("<p>ray</p>", Text(archive, 'C', "Ray"));
    }

    [Fact]
    public void ReadMetadata_ReadsValuesAndCounts()
    {
        using var archive = Open(new TestZimBuilder()
            .Add('C', "A", "<p>a</p>", title: "First")
            .Add('C', "B", "<p>b</p>")
            .Add('C', "style.css", "body{}", "text/css")
            .AddFrontArticleListing("A", "B")
            .AddMetadata("Name", "wikipedia_en_test")
            .AddMetadata("Title", "Test Wikipedia")
            .AddMetadata("Flavour", "nopic")
            .AddMetadata("Language", "eng")
            .AddMetadata("Date", "2026-08-02")
            .AddMetadata("Counter", "text/html=9;image/webp=3;video/webm=1;text/css=1")
            .Add('M', "Illustration_48x48@1", [9, 9], "image/png", compressed: false));

        var metadata = archive.ReadMetadata();

        Assert.Equal("wikipedia_en_test", metadata.Name);
        Assert.Equal("Test Wikipedia", metadata.Title);
        Assert.Equal("nopic", metadata.Flavour);
        Assert.Equal("eng", metadata.Language);
        Assert.Equal(new DateOnly(2026, 8, 2), metadata.Date);
        Assert.Equal(2, metadata.ArticleCount);
        Assert.Equal(4, metadata.MediaCount);
        Assert.Equal(string.Empty, metadata.Description);
        Assert.Equal(new byte[] { 9, 9 }, archive.GetIllustration());
    }

    [Fact]
    public void ReadMetadata_FallsBackToTheCounterWithoutAListing()
    {
        using var archive = Open(new TestZimBuilder()
            .Add('C', "A", "<p>a</p>")
            .AddMetadata("Counter", "text/html=7"));

        Assert.Equal(7, archive.ReadMetadata().ArticleCount);
        Assert.Null(archive.GetIllustration());
    }

    [Fact]
    public void PlanArticleWalk_YieldsOnlyHtmlArticlesAndResumes()
    {
        using var archive = Open(new TestZimBuilder()
            .Add('C', "A", "<p>a</p>", title: "Alpha")
            .Add('C', "B", "<p>b</p>")
            .Add('C', "C", "<p>c</p>")
            .Add('C', "style.css", "body{}", "text/css")
            .AddRedirect('C', "Alias", "A")
            .AddMetadata("Title", "Test"));

        var ct = TestContext.Current.CancellationToken;
        var walk = archive.PlanArticleWalk(ct);
        var all = walk.Read(ct: ct).ToList();
        var resumed = walk.Read(fromOrdinal: 2, ct).ToList();

        Assert.Equal(3, walk.Count);
        Assert.Equal(["A", "B", "C"], all.Select(a => a.Path).Order());
        Assert.Equal("Alpha", all.Single(a => a.Path == "A").Title);
        Assert.Equal("<p>b</p>", Encoding.UTF8.GetString(all.Single(a => a.Path == "B").Html.Span));
        Assert.Equal([0, 1, 2], all.Select(a => a.Ordinal));
        Assert.Equal(all[2].Path, Assert.Single(resumed).Path);
    }

    [Fact]
    public void PlanArticleWalk_UsesTheFrontArticleListingWhenPresent()
    {
        using var archive = Open(new TestZimBuilder()
            .Add('C', "Article", "<p>a</p>")
            .Add('C', "index", "<p>resource page</p>")
            .AddFrontArticleListing("Article"));

        Assert.Equal("Article", Assert.Single(archive.PlanArticleWalk(TestContext.Current.CancellationToken).Read(ct: TestContext.Current.CancellationToken)).Path);
    }

    [Fact]
    public async Task VerifyChecksum_DetectsCorruption()
    {
        var bytes = new TestZimBuilder().Add('C', "A", "<p>a</p>").Build();
        var good = Write(bytes);
        bytes[^40] ^= 0xFF;
        var bad = Write(bytes);

        Assert.True(await ZimChecksum.VerifyAsync(good, ct: TestContext.Current.CancellationToken));
        Assert.False(await ZimChecksum.VerifyAsync(bad, ct: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task VerifyChecksum_RejectsATruncatedFile()
    {
        var bytes = new TestZimBuilder().Add('C', "A", "<p>a</p>").Build();
        var truncated = Write(bytes[..^20]);

        await Assert.ThrowsAsync<ZimFormatException>(() => ZimChecksum.VerifyAsync(truncated, ct: TestContext.Current.CancellationToken));
        Assert.Throws<ZimFormatException>(() => ZimArchive.Open(truncated).Dispose());
    }

    [Fact]
    public void Decompress_RefusesAClusterThatExpandsPastTheLimit()
    {
        // 1 MB of zeros compresses to a few hundred bytes: the shape of a decompression bomb, at test scale.
        using var compressor = new ZstdSharp.Compressor();
        var bomb = compressor.Wrap(new byte[1024 * 1024]).ToArray();

        var error = Assert.Throws<ZimFormatException>(() => ZimCluster.Decompress(ZimCluster.CompressionZstd, bomb, maxBytes: 64 * 1024));
        Assert.Contains("decompresses to more than", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Open_RejectsAHeaderClaimingMoreClustersThanTheFileHolds()
    {
        var bytes = new TestZimBuilder().Add('C', "A", "<p>a</p>").Build();
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(28), uint.MaxValue);

        var error = Assert.Throws<ZimFormatException>(() => ZimArchive.Open(Write(bytes)).Dispose());
        Assert.Contains("more entries or clusters", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Open_RejectsFilesThatAreNotZim()
    {
        var path = Write(Encoding.UTF8.GetBytes(new string('x', 200)));

        Assert.Throws<ZimFormatException>(() => ZimArchive.Open(path).Dispose());
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);

    private static string Text(ZimArchive archive, char ns, string path)
        => Encoding.UTF8.GetString(archive.ReadContent(archive.FindEntry(ns, path)!)!.Value.Span);

    private ZimArchive Open(TestZimBuilder builder) => ZimArchive.Open(Write(builder.Build()));

    private string Write(byte[] bytes)
    {
        var path = Path.Combine(directory, $"{Guid.NewGuid():N}.zim");
        File.WriteAllBytes(path, bytes);
        return path;
    }
}
