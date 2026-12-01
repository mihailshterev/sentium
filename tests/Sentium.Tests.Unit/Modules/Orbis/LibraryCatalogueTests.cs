using Sentium.Orbis.Common;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Books;
using Xunit;

namespace Sentium.Tests.Unit.Modules.Orbis;

public sealed class LibraryCatalogueTests
{
    private static readonly DateTimeOffset Added = new(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("wikipedia_en_all_maxi_2026-08.zim", "wikipedia_en_all_maxi")]
    [InlineData("wikipedia_en_ray-charles_nopic_2026-08.zim", "wikipedia_en_ray-charles_nopic")]
    [InlineData("my-own-book.zim", "my-own-book")]
    [InlineData("gutenberg_en_all_2026-1.zim", "gutenberg_en_all_2026-1")]
    public void Slug_DropsOnlyATrailingYearMonth(string fileName, string slug)
    {
        Assert.Equal(slug, BookNaming.Slug(fileName));
    }

    [Fact]
    public void AssignStatuses_KeepsTheNewestVersionOfABookActive()
    {
        var older = Book("wikipedia_en_all_maxi_2026-05.zim", new DateOnly(2026, 5, 1));
        var newer = Book("wikipedia_en_all_maxi_2026-08.zim", new DateOnly(2026, 8, 1));
        var other = Book("gutenberg_en_all_2026-07.zim", new DateOnly(2026, 7, 1));

        LibraryScanner.AssignStatuses([older, newer, other]);

        Assert.Equal(BookStatus.Superseded, older.Status);
        Assert.Equal(BookStatus.Active, newer.Status);
        Assert.Equal(BookStatus.Active, other.Status);
    }

    [Fact]
    public void AssignStatuses_ReactivatesTheOlderVersionWhenTheNewerIsGone()
    {
        var older = Book("wikipedia_en_all_maxi_2026-05.zim", new DateOnly(2026, 5, 1));
        older.Status = BookStatus.Superseded;

        LibraryScanner.AssignStatuses([older]);

        Assert.Equal(BookStatus.Active, older.Status);
    }

    [Fact]
    public void AssignStatuses_RejectsACopyOfTheSameArchiveAndUnreadableFiles()
    {
        var original = Book("a_2026-08.zim", new DateOnly(2026, 8, 1));
        var copy = Book("copy-of-a.zim", new DateOnly(2026, 8, 1));
        copy.ZimId = original.ZimId;
        copy.AddedAt = Added.AddDays(1);
        var broken = Book("broken.zim", null);
        broken.ZimId = null;

        LibraryScanner.AssignStatuses([copy, original, broken]);

        Assert.Equal(BookStatus.Active, original.Status);
        Assert.Equal(BookStatus.Invalid, copy.Status);
        Assert.Contains("a_2026-08.zim", copy.LastError, StringComparison.Ordinal);
        Assert.Equal(BookStatus.Invalid, broken.Status);
    }

    [Fact]
    public void AssignStatuses_HoldsBackAnUnverifiedCopyWhileTheVerifiedBuildStaysServed()
    {
        var served = Book("wikipedia_en_all_maxi_2026-05.zim", new DateOnly(2026, 5, 1));
        var copied = Book("wikipedia_en_all_maxi_2026-11.zim", new DateOnly(2026, 11, 1));
        copied.LastVerifiedAt = null;

        LibraryScanner.AssignStatuses([served, copied]);

        Assert.Equal(BookStatus.Verifying, copied.Status);
        Assert.Equal(BookStatus.Active, served.Status);

        copied.LastVerifiedAt = Added;
        LibraryScanner.AssignStatuses([served, copied]);

        Assert.Equal(BookStatus.Active, copied.Status);
        Assert.Equal(BookStatus.Superseded, served.Status);
    }

    [Fact]
    public void ManifestRender_MatchesKiwixManage()
    {
        var book = Book("wikipedia_en_ray-charles_nopic_2026-08.zim", new DateOnly(2026, 8, 2));
        book.ZimId = Guid.Parse("5198c709-7c5b-169d-2fba-b93695942782");
        book.Title = "Ray Charles";
        book.Description = "Wikipedia articles about Ray Charles";
        book.Language = "eng";
        book.Creator = "Wikipedia";
        book.Publisher = "openZIM";
        book.Name = "wikipedia_en_ray-charles";
        book.Flavour = "nopic";
        book.Tags = "wikipedia;_category:wikipedia;_pictures:no";
        book.Illustration = [1, 2, 3];
        book.ArticleCount = 340;
        book.MediaCount = 25;
        book.SizeBytes = 1_838_638;

        var xml = LibraryManifestWriter.Render([book]);

        Assert.Equal(
            "<library version=\"20110515\">\n" +
            "  <book id=\"5198c709-7c5b-169d-2fba-b93695942782\" path=\"books/wikipedia_en_ray-charles_nopic_2026-08.zim\" " +
            "title=\"Ray Charles\" description=\"Wikipedia articles about Ray Charles\" language=\"eng\" creator=\"Wikipedia\" " +
            "publisher=\"openZIM\" name=\"wikipedia_en_ray-charles\" flavour=\"nopic\" tags=\"wikipedia;_category:wikipedia;_pictures:no\" " +
            "faviconMimeType=\"image/png\" favicon=\"AQID\" date=\"2026-08-02\" articleCount=\"340\" mediaCount=\"25\" size=\"1795\" />\n" +
            "</library>\n",
            xml.Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    [Fact]
    public void ManifestRender_WritesAnEmptyLibrary()
    {
        Assert.Equal("<library version=\"20110515\" />\n", LibraryManifestWriter.Render([]).Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    private static Book Book(string fileName, DateOnly? date) => new()
    {
        Id = Guid.NewGuid(),
        ZimId = Guid.NewGuid(),
        FileName = fileName,
        Slug = BookNaming.Slug(fileName),
        Date = date,
        AddedAt = Added,
        LastVerifiedAt = Added,
        Status = BookStatus.Active,
    };
}
