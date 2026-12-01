using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pgvector.EntityFrameworkCore;
using Sentium.Codex.Contracts;
using Sentium.Orbis.Data;
using Sentium.Orbis.Features.Indexing;

namespace Sentium.Orbis.Features.Search;

/// <summary>
/// Meaning-based search over the intro index. Without an index (none built yet) or without the embedding server it
/// returns nothing, so keyword search carries on alone.
/// </summary>
internal sealed class IntroSemanticSearch(
    OrbisDbContext db,
    IEmbeddingService embeddings,
    IOptions<RagOptions> ragOptions,
    ILogger<IntroSemanticSearch> logger)
{
    private const int SnippetChars = 280;

    public async Task<IReadOnlyList<SemanticIntroHit>> SearchAsync(string text, IReadOnlyCollection<Guid> bookIds, int topK, CancellationToken ct = default)
    {
        if (bookIds.Count == 0 || !await db.Intros.AnyAsync(i => bookIds.Contains(i.BookId), ct))
        {
            return [];
        }

        float[] embedding;
        try
        {
            embedding = await embeddings.GenerateEmbeddingAsync(text, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "The library's meaning search is unavailable (embedding failed); using keyword search only");
            return [];
        }

        var query = IntroIndexer.ToHalfVector(embedding);

        // The HNSW index is scanned before the book filter; iterative scan keeps walking the graph until topK rows
        // survive it. SET LOCAL needs a transaction.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SET LOCAL hnsw.iterative_scan = relaxed_order", ct);

        var hits = await db.Intros.AsNoTracking()
            .Where(i => bookIds.Contains(i.BookId))
            .Select(i => new { i.BookId, i.Path, i.Title, i.Intro, Distance = i.Embedding.CosineDistance(query) })
            .OrderBy(x => x.Distance)
            .Take(topK)
            .ToListAsync(ct);

        await transaction.CommitAsync(ct);

        var threshold = ragOptions.Value.ScoreThreshold;
        return [.. hits
            .Select(h => new SemanticIntroHit(h.BookId, h.Path, h.Title, Snippet(h.Intro), (float)(1 - h.Distance)))
            .Where(h => h.Score >= threshold)
            .OrderByDescending(h => h.Score)];
    }

    private static string Snippet(string intro) => Html.HtmlTextExtractor.Truncate(intro.Replace('\n', ' '), SnippetChars);
}
