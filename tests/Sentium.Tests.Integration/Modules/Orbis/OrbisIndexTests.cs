using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sentium.Aurora.Contracts;
using Sentium.Orbis.Contracts;
using Sentium.Orbis.Contracts.Models;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Books;
using Sentium.Orbis.Features.Indexing;
using Sentium.Orbis.Features.Maintenance;
using Sentium.Orbis.Features.Maps;
using Xunit;

namespace Sentium.Tests.Integration.Modules.Orbis;

/// <summary>
/// The intro index is built from the archive into pgvector (halfvec, HNSW), found by meaning through the agent facade,
/// and a newer build of the same book reuses the embeddings of its unchanged intros. The embedding server is replaced by
/// a deterministic word-overlap embedding; the indexing worker does not run in tests, so the indexer is driven directly.
/// </summary>
public sealed class OrbisIndexTests(OrbisWebApplicationFactory factory) : IClassFixture<OrbisWebApplicationFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Index_FindsArticlesByMeaningAndReusesUnchangedIntrosOfANewerBuild()
    {
        await ScanAsync();
        var first = await IndexNextAsync();
        Assert.NotNull(first);

        var progress = await ProgressAsync(first.Id);
        Assert.Equal(IntroIndexState.Completed, progress.State);
        Assert.Equal(2, progress.Indexed);
        Assert.Equal(0, progress.Reused);

        var library = factory.Services.GetRequiredService<ILibraryAgentAccess>();
        var hits = await library.SearchAsync(new LibrarySearchQuery("boiling water pathogens", 5), Ct);
        Assert.Equal("Water_purification", hits[0].Article);
        Assert.Equal(OrbisWebApplicationFactory.BookSlug, hits[0].Book);
        Assert.Contains("Boiling water kills most pathogens", hits[0].Snippet, StringComparison.Ordinal);

        var place = Assert.Single(await library.FindPlacesAsync("sofia", 5, Ct));
        Assert.Equal("Sofia", place.Article);
        Assert.Equal(42.6975, place.Latitude, 4);
        Assert.Equal(23.3242, place.Longitude, 4);
        Assert.Equal("article", place.Kind);
        Assert.Equal("/map?lat=42.6975&lon=23.3242&z=13", place.MapLink);

        // The test book's intros are all short, so there is no "article of the day" (the query still has to run).
        await using (var briefScope = factory.Services.CreateAsyncScope())
        {
            var brief = briefScope.ServiceProvider.GetServices<IDailyBriefSource>().Single(s => s.GetType().Name == "LibraryBriefSource");
            Assert.Null(await brief.CollectAsync(new DailyBriefContext(Guid.NewGuid(), new DateOnly(2026, 11, 29), TimeZoneInfo.Utc, DateTimeOffset.UtcNow), Ct));
        }

        using var client = factory.CreateClient();
        var inBounds = (await client.GetFromJsonAsync<List<PlaceDto>>("/api/orbis/places/in-bounds?west=23&south=42&east=24&north=43", Ct))!;
        Assert.Equal("Sofia", Assert.Single(inBounds).Title);
        Assert.Empty((await client.GetFromJsonAsync<List<PlaceDto>>("/api/orbis/places/in-bounds?west=0&south=0&east=1&north=1", Ct))!);

        await File.WriteAllBytesAsync(
            Path.Combine(factory.LibraryPath, "books", "test_en_survival_2026-12.zim"),
            OrbisWebApplicationFactory.BuildSurvivalBook(Guid.Parse("a0c1e8d2-3b4f-4c5d-8e6f-7a8b9c0d1e2f"), "2026-12-01"),
            Ct);
        await ScanAsync();

        var second = await IndexNextAsync();
        Assert.NotNull(second);
        Assert.Equal("test_en_survival_2026-12.zim", second.FileName);

        var updated = await ProgressAsync(second.Id);
        Assert.Equal(IntroIndexState.Completed, updated.State);
        Assert.Equal(2, updated.Indexed);
        Assert.Equal(2, updated.Reused);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<OrbisDbContext>();
        Assert.Equal(BookStatus.Superseded, (await db.Books.SingleAsync(b => b.Id == first.Id, Ct)).Status);
        Assert.Null(await IndexNextAsync());
    }

    private async Task ScanAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<LibraryScanner>().ScanAsync(Ct);
        await scope.ServiceProvider.GetRequiredService<BookIntegrityChecker>().VerifyPendingAsync(Ct);
    }

    private async Task<Book?> IndexNextAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var indexer = scope.ServiceProvider.GetRequiredService<IntroIndexer>();
        var book = await indexer.NextBookAsync(Ct);
        if (book is not null)
        {
            await indexer.IndexAsync(book, Ct);
        }

        return book;
    }

    private async Task<IntroIndexProgress> ProgressAsync(Guid bookId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OrbisDbContext>().IntroProgress.AsNoTracking().SingleAsync(p => p.BookId == bookId, Ct);
    }
}
