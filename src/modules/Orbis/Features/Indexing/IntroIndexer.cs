using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pgvector;
using Sentium.Codex.Contracts;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Html;
using Sentium.Orbis.Features.Zim;

namespace Sentium.Orbis.Features.Indexing;

/// <summary>
/// Builds the semantic intro index of one book: walks its articles cluster by cluster, extracts each lead, embeds
/// title + lead in batches and stores them with a checkpoint per batch. An intro that is unchanged since an older build
/// of the same book (same slug, path and hash) reuses that build's embedding, so a monthly update only embeds what
/// changed.
/// </summary>
internal sealed class IntroIndexer(
    OrbisDbContext db,
    IEmbeddingService embeddings,
    IOptions<RagOptions> ragOptions,
    IOptions<OrbisOptions> options,
    LibraryEvents events,
    TimeProvider timeProvider,
    ILogger<IntroIndexer> logger)
{
    public const int BatchSize = 32;

    private const int HashBytes = 16;

    /// <summary>
    /// Progress is saved per batch, but announced to the portal at most this often (a Wikipedia is 200 000 batches).
    /// </summary>
    private static readonly TimeSpan AnnounceInterval = TimeSpan.FromSeconds(5);

    private long lastAnnounced;

    /// <summary>
    /// The active book whose index is not finished, smallest first so small books become searchable quickly.
    /// </summary>
    public async Task<Book?> NextBookAsync(CancellationToken ct = default)
    {
        var finished = new[] { IntroIndexState.Completed, IntroIndexState.Unsupported, IntroIndexState.Failed };
        var done = db.IntroProgress.Where(p => finished.Contains(p.State)).Select(p => p.BookId);

        return await db.Books.AsNoTracking()
            .Where(b => b.Status == BookStatus.Active && !done.Contains(b.Id))
            .OrderBy(b => b.ArticleCount)
            .FirstOrDefaultAsync(ct);
    }

    public async Task IndexAsync(Book book, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(book);

        var progress = await db.IntroProgress.FirstOrDefaultAsync(p => p.BookId == book.Id, ct);
        if (progress is null)
        {
            progress = new IntroIndexProgress { BookId = book.Id, StartedAt = timeProvider.GetUtcNow() };
            db.IntroProgress.Add(progress);
        }

        progress.State = IntroIndexState.Running;
        progress.LastError = null;
        await SaveAsync(progress, ct);

        var path = new OrbisPaths(options.Value.LibraryPath).BookFile(book.FileName);
        try
        {
            using var archive = ZimArchive.Open(path);
            var walk = archive.PlanArticleWalk(ct);
            progress.TotalArticles = walk.Count;
            await SaveAsync(progress, ct);

            logger.LogInformation("Indexing the intros of {Title}: {Count} articles from #{Start}", book.Title, walk.Count, progress.NextOrdinal);

            var earlierBuilds = await db.Books.AsNoTracking()
                .Where(b => b.Slug == book.Slug && b.Id != book.Id)
                .Select(b => b.Id)
                .ToListAsync(ct);

            foreach (var batch in walk.Read(progress.NextOrdinal, ct).Chunk(BatchSize))
            {
                await IndexBatchAsync(book, earlierBuilds, batch, progress, ct);
            }

            progress.State = IntroIndexState.Completed;
            progress.CompletedAt = timeProvider.GetUtcNow();
            await SaveAsync(progress, ct);
            logger.LogInformation("Indexed {Indexed} intros of {Title} ({Reused} reused from an earlier build)", progress.Indexed, book.Title, progress.Reused);
        }
        catch (ZimUnsupportedCompressionException)
        {
            progress.State = IntroIndexState.Unsupported;
            progress.LastError = "This archive uses xz compression (built before about 2021); it is served and searched by keyword, but not by meaning.";
            await SaveAsync(progress, ct);
        }
        catch (Exception ex) when (ex is ZimFormatException or IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The intros of {FileName} could not be indexed", book.FileName);
            progress.State = IntroIndexState.Failed;
            progress.LastError = Clip(ex.Message);
            await SaveAsync(progress, ct);
        }
    }

    /// <summary>
    /// Re-embeds up to <see cref="BatchSize"/> intros embedded by another model than the configured one, from their
    /// stored text (the archives are not read again).
    /// </summary>
    /// <returns>The number re-embedded; 0 when none are left.</returns>
    public async Task<int> ReembedStaleBatchAsync(CancellationToken ct = default)
    {
        var model = ragOptions.Value.EmbeddingModelName;
        var stale = await db.Intros
            .Where(i => i.EmbeddingModel != model)
            .OrderBy(i => i.Id)
            .Take(BatchSize)
            .ToListAsync(ct);

        if (stale.Count == 0)
        {
            return 0;
        }

        var vectors = await embeddings.GenerateEmbeddingsAsync([.. stale.Select(i => EmbeddingText(i.Title, i.Intro))], ct);
        for (var i = 0; i < stale.Count; i++)
        {
            stale[i].Embedding = ToHalfVector(vectors[i]);
            stale[i].EmbeddingModel = model;
        }

        await db.SaveChangesAsync(ct);
        return stale.Count;
    }

    internal static string HashIntro(string title, string intro)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(EmbeddingText(title, intro)));
        return Convert.ToHexStringLower(hash.AsSpan(0, HashBytes));
    }

    internal static string EmbeddingText(string title, string intro) => $"{title}\n{intro}";

    internal static HalfVector ToHalfVector(float[] vector) => new(vector.Select(v => (Half)v).ToArray());

    private async Task IndexBatchAsync(Book book, List<Guid> earlierBuilds, ZimArticle[] batch, IntroIndexProgress progress, CancellationToken ct)
    {
        var model = ragOptions.Value.EmbeddingModelName;
        var intros = new List<ArticleIntro>(batch.Length);

        foreach (var article in batch)
        {
            var (lead, coordinates) = HtmlTextExtractor.ExtractIntro(Encoding.UTF8.GetString(article.Html.Span), OrbisLimits.IntroMaxChars);
            if (lead.Length == 0)
            {
                continue;
            }

            var title = Clip(article.Title, OrbisLimits.TitleMax);
            intros.Add(new ArticleIntro
            {
                BookId = book.Id,
                Path = article.Path.Length <= OrbisLimits.PathMax ? article.Path : article.Path[..OrbisLimits.PathMax],
                Title = title,
                Intro = lead,
                IntroHash = HashIntro(title, lead),
                EmbeddingModel = model,
                Latitude = coordinates?.Latitude,
                Longitude = coordinates?.Longitude,
            });
        }

        // A resumed run may repeat the batch it was in when it stopped.
        var paths = intros.Select(i => i.Path).ToList();
        var already = await db.Intros.AsNoTracking()
            .Where(i => i.BookId == book.Id && paths.Contains(i.Path))
            .Select(i => i.Path)
            .ToListAsync(ct);
        intros.RemoveAll(i => already.Contains(i.Path));

        var reused = await ReuseEarlierEmbeddingsAsync(earlierBuilds, intros, model, ct);

        var missing = intros.Where(i => i.Embedding is null).ToList();
        if (missing.Count > 0)
        {
            var vectors = await embeddings.GenerateEmbeddingsAsync([.. missing.Select(i => EmbeddingText(i.Title, i.Intro))], ct);
            for (var i = 0; i < missing.Count; i++)
            {
                missing[i].Embedding = ToHalfVector(vectors[i]);
            }
        }

        db.Intros.AddRange(intros);
        progress.NextOrdinal = batch[^1].Ordinal + 1;
        progress.Indexed += intros.Count;
        progress.Reused += reused;
        await SaveAsync(progress, ct);
        db.ChangeTracker.Clear();
        db.Attach(progress);
    }

    private async Task<int> ReuseEarlierEmbeddingsAsync(List<Guid> earlierBuilds, List<ArticleIntro> intros, string model, CancellationToken ct)
    {
        if (earlierBuilds.Count == 0 || intros.Count == 0)
        {
            return 0;
        }

        var hashes = intros.Select(i => i.IntroHash).ToList();
        var earlier = await db.Intros.AsNoTracking()
            .Where(i => earlierBuilds.Contains(i.BookId) && hashes.Contains(i.IntroHash) && i.EmbeddingModel == model)
            .Select(i => new { i.Path, i.IntroHash, i.Embedding })
            .ToListAsync(ct);

        var byKey = earlier.DistinctBy(e => (e.Path, e.IntroHash)).ToDictionary(e => (e.Path, e.IntroHash), e => e.Embedding);
        var reused = 0;
        foreach (var intro in intros)
        {
            if (byKey.TryGetValue((intro.Path, intro.IntroHash), out var embedding))
            {
                intro.Embedding = embedding;
                reused++;
            }
        }

        return reused;
    }

    private async Task SaveAsync(IntroIndexProgress progress, CancellationToken ct)
    {
        progress.UpdatedAt = timeProvider.GetUtcNow();
        await db.SaveChangesAsync(ct);

        if (progress.State != IntroIndexState.Running || timeProvider.GetElapsedTime(lastAnnounced) >= AnnounceInterval)
        {
            lastAnnounced = timeProvider.GetTimestamp();
            events.Changed();
        }
    }

    private static string Clip(string value) => Clip(value, OrbisLimits.ErrorMax);

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..max];
}
