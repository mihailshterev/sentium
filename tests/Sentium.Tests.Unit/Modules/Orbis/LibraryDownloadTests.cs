using System.Text;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Books;
using Sentium.Orbis.Features.Catalog;
using Sentium.Orbis.Features.Downloads;
using Sentium.Orbis.Features.Maintenance;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Orbis;

public sealed class LibraryDownloadTests
{
    private const string Feed =
        """
        <?xml version="1.0" encoding="UTF-8"?>
        <feed xmlns="http://www.w3.org/2005/Atom" xmlns:dc="http://purl.org/dc/terms/" xmlns:opds="https://specs.opds.io/opds-1.2">
          <id>32486fd6-0743-0f53-db4a-78cb93ebe0dc</id>
          <title>Filtered Entries</title>
          <entry>
            <id>urn:uuid:f215c060-6efa-ed76-ebca-82706f69f20e</id>
            <title>Ray Charles</title>
            <updated>2026-10-31T00:00:00Z</updated>
            <summary>Wikipedia articles about Ray Charles</summary>
            <language>eng</language>
            <name>wikipedia_en_ray-charles</name>
            <flavour>maxi</flavour>
            <category>wikipedia</category>
            <tags>wikipedia;_category:wikipedia;_pictures:yes</tags>
            <articleCount>25572</articleCount>
            <mediaCount>627</mediaCount>
            <link rel="http://opds-spec.org/image/thumbnail" href="/catalog/v2/illustration/f215c060-6efa-ed76-ebca-82706f69f20e/?size=48" type="image/png;width=48;height=48;scale=1"/>
            <link type="text/html" href="https://browse.library.kiwix.org/content/wikipedia_en_ray-charles_maxi_2026-10" />
            <dc:issued>2026-10-31T00:00:00Z</dc:issued>
            <link rel="http://opds-spec.org/acquisition/open-access" type="application/x-zim" href="https://lb.download.kiwix.org/zim/wikipedia/wikipedia_en_ray-charles_maxi_2026-10.zim.meta4" length="29887488" />
          </entry>
          <entry>
            <id>not-a-uuid</id>
            <title>Broken</title>
            <link rel="http://opds-spec.org/acquisition/open-access" type="application/x-zim" href="https://example.org/x.zim.meta4" />
          </entry>
          <entry>
            <id>urn:uuid:1069cd95-bab8-1494-b6ec-f402f990833b</id>
            <title>Insecure</title>
            <link rel="http://opds-spec.org/acquisition/open-access" type="application/x-zim" href="http://example.org/x.zim.meta4" />
          </entry>
        </feed>
        """;

    private const string Metalink =
        """
        <?xml version="1.0" encoding="UTF-8"?>
        <metalink xmlns="urn:ietf:params:xml:ns:metalink">
          <file name="wikipedia_en_ray-charles_nopic_2026-08.zim">
            <size>1838638</size>
            <hash type="md5">59bac3ec5f2e4533df27b22afb1131d9</hash>
            <hash type="sha-256">59EB2B233B1FCDD7DFD44679A519501DBD7B77FBEE80AC46AD90A57899459E62</hash>
            <url location="dk" priority="2">https://mirrors.dotsrc.org/kiwix/zim/wikipedia/wikipedia_en_ray-charles_nopic_2026-08.zim</url>
            <url location="se" priority="1">https://mirror.accum.se/mirror/kiwix.org/zim/wikipedia/wikipedia_en_ray-charles_nopic_2026-08.zim</url>
            <url location="xx" priority="3">http://insecure.example/wikipedia_en_ray-charles_nopic_2026-08.zim</url>
          </file>
        </metalink>
        """;

    [Fact]
    public async Task OpdsParser_ReadsEntriesAndSkipsUnusableOnes()
    {
        await using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Feed));

        var entries = new List<CatalogFeedEntry>();
        await foreach (var entry in OpdsCatalogParser.ParseAsync(stream, ct: TestContext.Current.CancellationToken))
        {
            entries.Add(entry);
        }

        var ray = Assert.Single(entries);
        Assert.Equal(Guid.Parse("f215c060-6efa-ed76-ebca-82706f69f20e"), ray.Id);
        Assert.Equal("wikipedia_en_ray-charles", ray.Name);
        Assert.Equal("maxi", ray.Flavour);
        Assert.Equal("eng", ray.Language);
        Assert.Equal("wikipedia", ray.Category);
        Assert.Equal(25572, ray.ArticleCount);
        Assert.Equal(new DateOnly(2026, 10, 31), ray.Date);
        Assert.Equal(29887488, ray.SizeBytes);
        Assert.Equal("https://lb.download.kiwix.org/zim/wikipedia/wikipedia_en_ray-charles_maxi_2026-10.zim.meta4", ray.Meta4Url);
        Assert.Equal("/catalog/v2/illustration/f215c060-6efa-ed76-ebca-82706f69f20e/?size=48", ray.IllustrationPath);
    }

    [Fact]
    public void Meta4Parser_ReadsNameSizeHashAndHttpsMirrorsByPriority()
    {
        var file = Meta4Parser.Parse(Metalink);

        Assert.NotNull(file);
        Assert.Equal("wikipedia_en_ray-charles_nopic_2026-08.zim", file.Name);
        Assert.Equal(1838638, file.Size);
        Assert.Equal("59eb2b233b1fcdd7dfd44679a519501dbd7b77fbee80ac46ad90a57899459e62", file.Sha256);
        Assert.Equal(["mirror.accum.se", "mirrors.dotsrc.org"], file.Mirrors.Select(m => m.Host));
        Assert.Equal(3, Meta4Parser.Parse(Metalink, requireHttps: false)!.Mirrors.Count);
    }

    [Theory]
    [InlineData("../evil.zim")]
    [InlineData("books/evil.zim")]
    [InlineData("C:\\evil.zim")]
    [InlineData(".hidden.zim")]
    [InlineData("notzim.exe")]
    public void Meta4Parser_RejectsFileNamesThatAreNotPlainZimNames(string name)
    {
        Assert.Null(Meta4Parser.Parse(Metalink.Replace("wikipedia_en_ray-charles_nopic_2026-08.zim\">", $"{name}\">", StringComparison.Ordinal)));
    }

    [Fact]
    public void Meta4Parser_RejectsDocumentsWithoutAChecksum()
    {
        Assert.Null(Meta4Parser.Parse(Metalink.Replace("type=\"sha-256\"", "type=\"sha-1\"", StringComparison.Ordinal)));
        Assert.Null(Meta4Parser.Parse("<not xml"));
    }

    [Fact]
    public void UpdateMatch_FindsTheNewestNewerBuildOfTheSameBookAndFlavour()
    {
        var installed = new Book { Name = "wikipedia_en_all", Flavour = "maxi", Date = new DateOnly(2026, 5, 1), ZimId = Guid.NewGuid(), Status = BookStatus.Active };
        CatalogEntry[] entries =
        [
            Entry("wikipedia_en_all", "maxi", new DateOnly(2026, 8, 1)),
            Entry("wikipedia_en_all", "maxi", new DateOnly(2026, 11, 1)),
            Entry("wikipedia_en_all", "nopic", new DateOnly(2026, 12, 1)),
            Entry("wikipedia_en_all", "maxi", new DateOnly(2026, 1, 1)),
        ];

        var update = Assert.Single(UpdateChecker.Match([installed], entries));
        Assert.Equal(new DateOnly(2026, 11, 1), update.Entry.Date);

        installed.Date = new DateOnly(2026, 11, 1);
        Assert.Empty(UpdateChecker.Match([installed], entries));
    }

    [Fact]
    public void Prune_KeepsTheRequestedOlderBuildsOnlyOnceTheNewOneIsVerified()
    {
        var active = Book("w_2026-11.zim", new DateOnly(2026, 11, 1), BookStatus.Active);
        var august = Book("w_2026-08.zim", new DateOnly(2026, 8, 1), BookStatus.Superseded);
        var may = Book("w_2026-05.zim", new DateOnly(2026, 5, 1), BookStatus.Superseded);

        Assert.Empty(LibraryPruner.SelectPrunable([active, august, may], keepPreviousVersions: 0));

        active.LastVerifiedAt = DateTimeOffset.UtcNow;
        Assert.Equal([august, may], LibraryPruner.SelectPrunable([active, august, may], keepPreviousVersions: 0));
        Assert.Equal([may], LibraryPruner.SelectPrunable([active, august, may], keepPreviousVersions: 1));
    }

    [Fact]
    public void AssignStatuses_KeepsADamagedBookOutOfServiceAndLetsTheOlderBuildTakeOver()
    {
        var damaged = Book("w_2026-11.zim", new DateOnly(2026, 11, 1), BookStatus.Active);
        damaged.ChecksumFailed = true;
        var older = Book("w_2026-08.zim", new DateOnly(2026, 8, 1), BookStatus.Superseded);
        older.LastVerifiedAt = DateTimeOffset.UtcNow;

        LibraryScanner.AssignStatuses([damaged, older]);

        Assert.Equal(BookStatus.Corrupt, damaged.Status);
        Assert.Equal(BookStatus.Active, older.Status);
    }

    [Fact]
    public async Task BandwidthLimiter_WaitsOnlyWhenAheadOfTheLimit()
    {
        var unlimited = new BandwidthLimiter(0, TimeProvider.System);
        var started = DateTime.UtcNow;
        await unlimited.ThrottleAsync(100_000_000, TestContext.Current.CancellationToken);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(1));

        // 8 Mbit/s = 1 MB/s, so 200 KB should take about 200 ms.
        var limited = new BandwidthLimiter(8, TimeProvider.System);
        started = DateTime.UtcNow;
        await limited.ThrottleAsync(200_000, TestContext.Current.CancellationToken);
        Assert.InRange(DateTime.UtcNow - started, TimeSpan.FromMilliseconds(150), TimeSpan.FromSeconds(2));
    }

    private static CatalogEntry Entry(string name, string flavour, DateOnly date)
        => new() { Id = Guid.NewGuid(), Name = name, Flavour = flavour, Date = date };

    private static Book Book(string fileName, DateOnly date, BookStatus status) => new()
    {
        Id = Guid.NewGuid(),
        ZimId = Guid.NewGuid(),
        FileName = fileName,
        Slug = "w",
        Date = date,
        Status = status,
    };
}
