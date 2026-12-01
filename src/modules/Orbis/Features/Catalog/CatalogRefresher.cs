using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Catalog;

/// <summary>
/// Mirrors the Kiwix catalog into <c>orbis.catalog_entries</c>. Offline is an expected state, not an error: the cached
/// catalog stays as it was and the attempt is recorded, so the portal can show "catalog as of …".
/// </summary>
internal sealed class CatalogRefresher(
    OrbisDbContext db,
    IHttpClientFactory httpClientFactory,
    IOptions<OrbisOptions> options,
    TimeProvider timeProvider,
    ILogger<CatalogRefresher> logger)
{
    public const string HttpClientName = "orbis-catalog";

    private const string EntriesPath = "entries?count=-1";

    /// <returns><see langword="false"/> when the catalog could not be fetched (offline, or the server failed).</returns>
    public async Task<bool> RefreshAsync(CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();
        var state = await db.CatalogStates.FindAsync([CatalogState.SingletonId], ct);
        if (state is null)
        {
            state = new CatalogState();
            db.CatalogStates.Add(state);
        }

        state.LastAttemptAt = now;

        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.GetAsync(new Uri(options.Value.CatalogUrl, EntriesPath), HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();

            await using var feed = await response.Content.ReadAsStreamAsync(ct);
            var count = await MergeAsync(OpdsCatalogParser.ParseAsync(feed, options.Value.RequireHttpsMirrors, ct), now, ct);

            state.RefreshedAt = now;
            state.EntryCount = count;
            state.LastError = null;
            await db.SaveChangesAsync(ct);

            await db.CatalogEntries.Where(e => e.SeenAt < now).ExecuteDeleteAsync(ct);
            logger.LogInformation("Refreshed the Kiwix catalog: {Count} books", count);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Xml.XmlException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogInformation("The Kiwix catalog could not be refreshed ({Reason}); keeping the cached catalog", ex.Message);

            db.ChangeTracker.Clear();
            var failed = await db.CatalogStates.FindAsync([CatalogState.SingletonId], ct) ?? db.CatalogStates.Add(new CatalogState()).Entity;
            failed.LastAttemptAt = now;
            failed.LastError = ex.Message.Length <= OrbisLimits.ErrorMax ? ex.Message : ex.Message[..OrbisLimits.ErrorMax];
            await db.SaveChangesAsync(ct);
            return false;
        }
    }

    private async Task<int> MergeAsync(IAsyncEnumerable<CatalogFeedEntry> feed, DateTimeOffset now, CancellationToken ct)
    {
        var existing = await db.CatalogEntries.ToDictionaryAsync(e => e.Id, ct);
        var count = 0;

        await foreach (var item in feed)
        {
            if (!existing.TryGetValue(item.Id, out var entry))
            {
                entry = new CatalogEntry { Id = item.Id };
                db.CatalogEntries.Add(entry);
                existing[item.Id] = entry;
            }

            entry.Name = Clip(item.Name, OrbisLimits.NameMax);
            entry.Flavour = Clip(item.Flavour, OrbisLimits.NameMax);
            entry.Title = Clip(item.Title, OrbisLimits.TitleMax);
            entry.Summary = Clip(item.Summary, OrbisLimits.DescriptionMax);
            entry.Language = Clip(item.Language, OrbisLimits.LanguageMax);
            entry.Category = Clip(item.Category, OrbisLimits.NameMax);
            entry.Tags = Clip(item.Tags, OrbisLimits.TagsMax);
            entry.ArticleCount = item.ArticleCount;
            entry.MediaCount = item.MediaCount;
            entry.Date = item.Date;
            entry.SizeBytes = item.SizeBytes;
            entry.Meta4Url = Clip(item.Meta4Url, OrbisLimits.UrlMax);
            entry.IllustrationPath = item.IllustrationPath is null ? null : Clip(item.IllustrationPath, OrbisLimits.UrlMax);
            entry.SeenAt = now;
            count++;
        }

        return count;
    }

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..max];
}
