using Sentium.Orbis.Features.Html;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Orbis;

public sealed class HtmlTextExtractorTests
{
    private const string WikipediaPage =
        """
        <!DOCTYPE html><html><head><title>Sofia</title><style>p{color:red}</style></head>
        <body><main><header><h1 id="firstHeading">Sofia</h1></header>
        <div class="mw-parser-output"><section data-mw-section-id="0">
        <p class="mw-empty-elt"></p>
        <div class="hatnote">For other uses, see Sofia (disambiguation).</div>
        <table class="infobox"><tr><th>Country</th><td>Bulgaria</td></tr>
        <tr><td>Coordinates</td><td><span class="geo-dec">42.7°N 23.3°E</span><span class="geo">42.6975; 23.3242</span></td></tr></table>
        <p><b>Sofia</b> is the capital and largest city of <a href="Bulgaria">Bulgaria</a>.<sup class="mw-ref reference"><a>[1]</a></sup>
        It is situated in the   Sofia Valley &amp; at the foot of Vitosha.</p>
        <p>It has been an area of human habitation since at least 7000&nbsp;BC.</p>
        <script>alert("x")</script>
        </section>
        <section data-mw-section-id="1"><h2 id="History">History<span class="mw-editsection">[edit]</span></h2>
        <p>Founded as Serdica.</p>
        <section data-mw-section-id="2"><h3 id="Middle_Ages">Middle Ages</h3>
        <ul><li>Bulgarian Empire</li><li>Ottoman rule</li></ul></section></section>
        <section><h2 id="Climate">Climate</h2><table><tr><th>Month</th><th>Jan</th></tr><tr><td>Mean</td><td>−1.5</td></tr></table>
        <div class="mw-references-wrap"><ol><li>Reference text</li></ol></div>
        <div role="navigation" class="navbox"><div><h2>Navbox heading</h2>Links</div></div></section>
        </div></main><div class="zim-footer">This article is issued from Wikipedia.</div></body></html>
        """;

    [Fact]
    public void Extract_LeadIsProseWithoutInfoboxHatnoteOrCitations()
    {
        var article = HtmlTextExtractor.Extract(WikipediaPage);

        Assert.Equal(
            "Sofia is the capital and largest city of Bulgaria. It is situated in the Sofia Valley & at the foot of Vitosha.\n" +
            "It has been an area of human habitation since at least 7000 BC.",
            article.Lead);
    }

    [Fact]
    public void Extract_SplitsSectionsAtH2AndH3WithAnchors()
    {
        var article = HtmlTextExtractor.Extract(WikipediaPage);

        Assert.Equal(["", "History", "Middle Ages", "Climate"], article.Sections.Select(s => s.Heading));
        Assert.Equal([1, 2, 3, 2], article.Sections.Select(s => s.Level));

        var history = article.Sections[1];
        Assert.Equal("History", history.Anchor);
        Assert.Equal("Founded as Serdica.", history.Text);

        Assert.Equal("- Bulgarian Empire\n- Ottoman rule", article.Sections[2].Text);
    }

    [Fact]
    public void Extract_KeepsTablesAsRowsButDropsReferencesNavboxesAndFooter()
    {
        var article = HtmlTextExtractor.Extract(WikipediaPage);

        Assert.Equal("Month | Jan\nMean | −1.5", article.Sections[3].Text);
        Assert.Contains("Country | Bulgaria", article.Sections[0].Text, StringComparison.Ordinal);

        var all = string.Join('\n', article.Sections.Select(s => s.Text));
        Assert.DoesNotContain("Reference text", all, StringComparison.Ordinal);
        Assert.DoesNotContain("Navbox", all, StringComparison.Ordinal);
        Assert.DoesNotContain("issued from", all, StringComparison.Ordinal);
        Assert.DoesNotContain("alert", all, StringComparison.Ordinal);
        Assert.DoesNotContain("[1]", all, StringComparison.Ordinal);
        Assert.DoesNotContain("[edit]", all, StringComparison.Ordinal);
    }

    [Fact]
    public void Extract_ReadsCoordinatesFromTheGeoMicroformat()
    {
        var article = HtmlTextExtractor.Extract(WikipediaPage);

        Assert.Equal(new GeoPoint(42.6975, 23.3242), article.Coordinates);
    }

    [Fact]
    public void ExtractLead_StopsAtTheFirstSectionAndTruncatesAtAWord()
    {
        var lead = HtmlTextExtractor.ExtractLead(WikipediaPage, maxChars: 40);

        Assert.Equal("Sofia is the capital and largest city…", lead);
    }

    [Fact]
    public void ExtractLead_TopsUpAShortOpeningFromTheNextSection()
    {
        const string page = "<body><h1>How do I boil water?</h1><p>Short.</p><h2>Answer</h2>" +
            "<p>Bring it to a rolling boil for at least one minute; at altitudes above 2000 metres, boil for three minutes.</p></body>";

        var lead = HtmlTextExtractor.ExtractLead(page, maxChars: 500);

        Assert.StartsWith("Short.\nBring it to a rolling boil", lead, StringComparison.Ordinal);
    }

    [Fact]
    public void Extract_PreservesWhitespaceInPre()
    {
        var article = HtmlTextExtractor.Extract("<body><p>Run:</p><pre>dotnet  build\n  --no-restore</pre></body>");

        Assert.Equal("Run:\ndotnet  build\n--no-restore", article.Sections[0].Text);
    }

    [Fact]
    public void Extract_SurvivesBrokenMarkup()
    {
        var article = HtmlTextExtractor.Extract("<p>1 < 2 and <b>bold <i>unclosed</p><div class=\"navbox\"><div>never closed");

        Assert.Equal("1 < 2 and bold unclosed", article.Lead);
    }

    [Theory]
    [InlineData("short", 10, "short")]
    [InlineData("one two three four", 9, "one two…")]
    [InlineData("abcdefghijkl", 5, "abcde…")]
    public void Truncate_CutsAtWordBoundaries(string text, int max, string expected)
    {
        Assert.Equal(expected, HtmlTextExtractor.Truncate(text, max));
    }
}
