using Sentium.Orbis.Common;
using Sentium.Orbis.Contracts.Models;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Html;
using Sentium.Orbis.Features.Kiwix;
using Sentium.Orbis.Features.Search;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Orbis;

public sealed class LibrarySearchTests
{
    private const string KiwixSearchXml =
        """
        <?xml version="1.0" encoding="UTF-8"?>
        <rss version="2.0" xmlns:opensearch="http://a9.com/-/spec/opensearch/1.1/" xmlns:atom="http://www.w3.org/2005/Atom">
          <channel>
            <title>Search: piano</title>
            <opensearch:totalResults>61</opensearch:totalResults>
            <item>
              <title>Baby Grand</title>
              <link>/api/orbis/kiwix/content/wikipedia_en_ray-charles_nopic_2026-08/Baby_Grand</link>
              <description>...<b>piano</b> (left-channel) Ray &amp; Billy......</description>
              <book><title>Ray Charles</title></book>
            </item>
            <item>
              <title>Sticks and Stones (Titus Turner song)</title>
              <link>/api/orbis/kiwix/content/wikipedia_en_ray-charles_nopic_2026-08/Sticks_and_Stones_%28Titus_Turner_song%29</link>
              <description>A song</description>
            </item>
            <item>
              <title>Elsewhere</title>
              <link>/somewhere/else</link>
            </item>
          </channel>
        </rss>
        """;

    [Fact]
    public void ParseSearch_ReadsTotalsPathsAndCleanSnippets()
    {
        var page = KiwixClient.ParseSearch(KiwixSearchXml);

        Assert.Equal(61, page.Total);
        Assert.Equal(2, page.Items.Count);
        Assert.Equal(new KiwixSearchItem("wikipedia_en_ray-charles_nopic_2026-08", "Baby_Grand", "Baby Grand", "piano (left-channel) Ray & Billy"), page.Items[0]);
        Assert.Equal("Sticks_and_Stones_(Titus_Turner_song)", page.Items[1].Path);
    }

    [Fact]
    public void Interleave_TakesOneOfEachRankInTurn()
    {
        var merged = LibrarySearchService.Interleave<string>([["a1", "a2", "a3"], ["b1"], ["c1", "c2"]]);

        Assert.Equal(["a1", "b1", "c1", "a2", "c2", "a3"], merged);
    }

    [Fact]
    public void SelectSections_ReturnsASectionWithItsSubsections()
    {
        ArticleTextSection[] sections =
        [
            new(string.Empty, 1, null, "Lead"),
            new("Career", 2, "Career", string.Empty),
            new("Early years", 3, "Early_years", "Early"),
            new("Later years", 3, "Later_years", "Later"),
            new("Legacy", 2, "Legacy", "Legacy text"),
        ];

        Assert.Equal(["Career", "Early years", "Later years"], ArticleReader.SelectSections(sections, "career").Select(s => s.Heading));
        Assert.Equal(["Later years"], ArticleReader.SelectSections(sections, "Later_years").Select(s => s.Heading));
        Assert.Equal(["Legacy"], ArticleReader.SelectSections(sections, "leg").Select(s => s.Heading));
        Assert.Equal(5, ArticleReader.SelectSections(sections, "No such section").Count);
        Assert.Equal(5, ArticleReader.SelectSections(sections, null).Count);
    }

    [Fact]
    public void Compose_BuildsHeadedTextAndALinkToTheSection()
    {
        var book = new Book { Slug = "wikipedia_en_all_maxi", Title = "Wikipedia", FileName = "wikipedia_en_all_maxi_2026-08.zim", Status = BookStatus.Active };
        var html = "<body><p>Sofia is the capital of Bulgaria.</p><h2 id=\"History\">History</h2><p>Founded as Serdica.</p></body>";

        var whole = ArticleReader.Compose(book, new ArticleReader.FoundArticle("Sofia", "Sofia", html), new LibraryReadRequest("Sofia", null, null, 5000));
        var history = ArticleReader.Compose(book, new ArticleReader.FoundArticle("Sofia", "Sofia", html), new LibraryReadRequest("Sofia", null, "History", 5000));

        Assert.Equal("Sofia is the capital of Bulgaria.\n\n## History\nFounded as Serdica.", whole.Text);
        Assert.Equal(["History"], whole.Sections);
        Assert.False(whole.Truncated);
        Assert.Equal("/orbis/read/wikipedia_en_all_maxi/Sofia", whole.Link);

        Assert.Equal("## History\nFounded as Serdica.", history.Text);
        Assert.Equal("/orbis/read/wikipedia_en_all_maxi/Sofia#History", history.Link);
    }

    [Fact]
    public void ArticleLink_EscapesEachPathSegment()
    {
        Assert.Equal("/orbis/read/devdocs_en_python/library/os.path%20%28x%29", OrbisLinks.Article("devdocs_en_python", "library/os.path (x)"));
    }
}
