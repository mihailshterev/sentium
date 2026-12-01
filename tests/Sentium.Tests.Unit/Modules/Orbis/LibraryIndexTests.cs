using Sentium.Orbis.Contracts.Models;
using Sentium.Orbis.Features.Html;
using Sentium.Orbis.Features.Indexing;
using Sentium.Orbis.Features.Search;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Orbis;

public sealed class LibraryIndexTests
{
    [Fact]
    public void Fuse_RanksArticlesFoundByBothListsFirstAndKeepsTheFirstSnippet()
    {
        LibrarySearchHit[] keyword = [Hit("A", "keyword snippet"), Hit("B", "b"), Hit("C", "c")];
        LibrarySearchHit[] meaning = [Hit("D", "d"), Hit("C", "meaning snippet"), Hit("A", "meaning a")];

        var fused = LibrarySearchService.Fuse([keyword, meaning]);

        Assert.Equal(["A", "C", "D", "B"], fused.Select(h => h.Article));
        Assert.Equal("keyword snippet", fused[0].Snippet);
    }

    [Fact]
    public void Fuse_FillsAMissingSnippetFromTheOtherList()
    {
        var fused = LibrarySearchService.Fuse([[Hit("A", string.Empty)], [Hit("A", "from meaning")]]);

        Assert.Equal("from meaning", Assert.Single(fused).Snippet);
    }

    [Fact]
    public void HashIntro_IsStableAndChangesWithTheText()
    {
        var hash = IntroIndexer.HashIntro("Sofia", "Sofia is the capital of Bulgaria.");

        Assert.Equal(32, hash.Length);
        Assert.Equal(hash, IntroIndexer.HashIntro("Sofia", "Sofia is the capital of Bulgaria."));
        Assert.NotEqual(hash, IntroIndexer.HashIntro("Sofia", "Sofia is the capital and largest city of Bulgaria."));
        Assert.NotEqual(hash, IntroIndexer.HashIntro("Sofia (city)", "Sofia is the capital of Bulgaria."));
    }

    [Fact]
    public void ExtractIntro_ReturnsTheLeadAndTheInfoboxCoordinates()
    {
        const string page = "<body><table class=\"infobox\"><tr><td><span class=\"geo\">42.6975; 23.3242</span></td></tr></table>" +
            "<p>Sofia is the capital and largest city of Bulgaria, at the foot of Vitosha mountain.</p><h2>History</h2><p>Serdica.</p></body>";

        var (lead, coordinates) = HtmlTextExtractor.ExtractIntro(page, 500);

        Assert.Equal("Sofia is the capital and largest city of Bulgaria, at the foot of Vitosha mountain.", lead);
        Assert.Equal(new GeoPoint(42.6975, 23.3242), coordinates);
    }

    [Fact]
    public void ToHalfVector_KeepsEveryDimension()
    {
        var vector = IntroIndexer.ToHalfVector([0.5f, -1f, 0.25f]);

        Assert.Equal([(Half)0.5f, (Half)(-1f), (Half)0.25f], vector.ToArray());
    }

    private static LibrarySearchHit Hit(string article, string snippet) => new("book", "Book", article, article, snippet, $"/orbis/read/book/{article}");
}
