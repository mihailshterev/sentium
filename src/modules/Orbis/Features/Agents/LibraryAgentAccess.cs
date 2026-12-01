using Sentium.Orbis.Contracts;
using Sentium.Orbis.Contracts.Models;
using Sentium.Orbis.Common;
using Sentium.Orbis.Features.Books;
using Sentium.Orbis.Features.Maps;
using Sentium.Orbis.Features.Search;

namespace Sentium.Orbis.Features.Agents;

/// <summary>
/// Singleton facade for agent tools; each call opens its own DI scope for the catalogue's DbContext.
/// </summary>
internal sealed class LibraryAgentAccess(IServiceScopeFactory scopeFactory) : ILibraryAgentAccess
{
    public async Task<bool> IsEnabledAsync(CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<LibraryGate>().IsOnAsync(ct);
    }

    public async Task<LibraryOverview> GetOverviewAsync(CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var books = await scope.ServiceProvider.GetRequiredService<LibraryCatalog>().GetActiveAsync(ct);

        return new LibraryOverview([.. books.Select(b => new LibraryBook(
            b.Slug,
            b.Title,
            b.Description,
            b.Language,
            b.ArticleCount,
            b.Date,
            b.HasFullTextIndex))]);
    }

    public async Task<IReadOnlyList<LibrarySearchHit>> SearchAsync(LibrarySearchQuery query, CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<LibrarySearchService>().SearchAsync(query, ct);
    }

    public async Task<LibraryArticle?> ReadAsync(LibraryReadRequest request, CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ArticleReader>().ReadAsync(request, ct);
    }

    public async Task<IReadOnlyList<LibraryPlace>> FindPlacesAsync(string name, int limit, CancellationToken ct = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var places = await scope.ServiceProvider.GetRequiredService<PlaceSearch>().FindAsync(name, limit, ct: ct);

        return [.. places.Select(p => new LibraryPlace(
            p.Title,
            p.LocalName,
            p.Kind,
            p.KindDetail,
            p.Latitude,
            p.Longitude,
            p.Book,
            p.Article,
            p.Link,
            OrbisLinks.Map(p.Latitude, p.Longitude, p.Zoom)))];
    }
}
