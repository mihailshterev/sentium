using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sentium.Core.Results;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Catalog;

/// <summary>
/// Browses the cached catalog, marking each entry as installed, updatable or downloading. Book icons are fetched from
/// the catalog the first time they are shown and kept, so a catalog seen once online still looks right offline.
/// </summary>
internal sealed class CatalogQueryService(
    OrbisDbContext db,
    IHttpClientFactory httpClientFactory,
    IOptions<OrbisOptions> options,
    ILogger<CatalogQueryService> logger)
{
    private const int MaxIllustrationBytes = 256 * 1024;

    private static readonly DownloadState[] ActiveDownloadStates = [DownloadState.Queued, DownloadState.Running, DownloadState.Verifying, DownloadState.Paused];
    private static readonly BookStatus[] InstalledStatuses = [BookStatus.Active, BookStatus.Superseded];

    public async Task<CatalogStatusDto> GetStatusAsync(CancellationToken ct = default)
    {
        var state = await db.CatalogStates.AsNoTracking().FirstOrDefaultAsync(ct);
        return new CatalogStatusDto(state?.RefreshedAt, state?.LastAttemptAt, state?.LastError, state?.EntryCount ?? 0);
    }

    public async Task<PagedResponse<CatalogEntryDto>> ListAsync(CatalogQuery query, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var (page, pageSize) = query.Normalize();
        var entries = db.CatalogEntries.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var pattern = SqlLike.Contains(query.Q.Trim());
            entries = entries.Where(e =>
                EF.Functions.ILike(e.Title, pattern, SqlLike.EscapeCharacter)
                || EF.Functions.ILike(e.Name, pattern, SqlLike.EscapeCharacter)
                || EF.Functions.ILike(e.Summary, pattern, SqlLike.EscapeCharacter));
        }

        if (!string.IsNullOrWhiteSpace(query.Language))
        {
            var language = query.Language.Trim();
            entries = entries.Where(e => e.Language == language);
        }

        if (!string.IsNullOrWhiteSpace(query.Category))
        {
            var category = query.Category.Trim();
            entries = entries.Where(e => e.Category == category);
        }

        var total = await entries.CountAsync(ct);
        var items = await entries
            .OrderBy(e => e.Title)
            .ThenBy(e => e.Name)
            .ThenByDescending(e => e.SizeBytes)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var names = items.Select(e => e.Name).Distinct().ToList();
        var books = await db.Books.AsNoTracking()
            .Where(b => names.Contains(b.Name) && InstalledStatuses.Contains(b.Status))
            .Select(b => new { b.Name, b.Flavour, b.ZimId, b.Date })
            .ToListAsync(ct);
        var downloads = await db.Downloads.AsNoTracking()
            .Where(d => names.Contains(d.Name) && ActiveDownloadStates.Contains(d.State))
            .Select(d => new { d.Id, d.Name, d.Flavour })
            .ToListAsync(ct);

        var dtos = items.Select(entry =>
        {
            var download = downloads.FirstOrDefault(d => d.Name == entry.Name && d.Flavour == entry.Flavour);
            var installed = books.Where(b => b.Name == entry.Name && b.Flavour == entry.Flavour).ToList();
            var newestInstalled = installed.Max(b => b.Date);

            var install = download is not null ? CatalogInstallState.Downloading
                : installed.Any(b => b.ZimId == entry.Id) ? CatalogInstallState.Installed
                : installed.Count > 0 && (entry.Date ?? DateOnly.MinValue) > (newestInstalled ?? DateOnly.MinValue) ? CatalogInstallState.UpdateAvailable
                : installed.Count > 0 ? CatalogInstallState.Installed
                : CatalogInstallState.NotInstalled;

            return new CatalogEntryDto(
                entry.Id, entry.Name, entry.Flavour, entry.Title, entry.Summary, entry.Language, entry.Category,
                entry.ArticleCount, entry.MediaCount, entry.Date, entry.SizeBytes, entry.IllustrationPath is not null,
                install, newestInstalled, download?.Id);
        }).ToList();

        return PagedResponse<CatalogEntryDto>.Create(dtos, total, page, pageSize);
    }

    public async Task<CatalogFacetsDto> GetFacetsAsync(CancellationToken ct = default)
    {
        var languages = await db.CatalogEntries.AsNoTracking()
            .GroupBy(e => e.Language)
            .Select(g => new CatalogFacet(g.Key, g.Count()))
            .ToListAsync(ct);
        var categories = await db.CatalogEntries.AsNoTracking()
            .GroupBy(e => e.Category)
            .Select(g => new CatalogFacet(g.Key, g.Count()))
            .ToListAsync(ct);

        return new CatalogFacetsDto(
            [.. languages.Where(f => f.Value.Length > 0).OrderByDescending(f => f.Count)],
            [.. categories.Where(f => f.Value.Length > 0).OrderBy(f => f.Value, StringComparer.Ordinal)]);
    }

    /// <summary>
    /// <see langword="null"/> when the entry has no icon, or it was never fetched and the catalog is unreachable.
    /// </summary>
    public async Task<byte[]?> GetIllustrationAsync(Guid id, CancellationToken ct = default)
    {
        var entry = await db.CatalogEntries.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (entry is null || entry.IllustrationPath is null)
        {
            return null;
        }

        if (entry.Illustration is { Length: > 0 } cached)
        {
            return cached;
        }

        try
        {
            var client = httpClientFactory.CreateClient(CatalogRefresher.HttpClientName);
            var bytes = await client.GetByteArrayAsync(new Uri(options.Value.CatalogUrl, entry.IllustrationPath), ct);
            if (bytes.Length is 0 or > MaxIllustrationBytes)
            {
                return null;
            }

            entry.Illustration = bytes;
            await db.SaveChangesAsync(ct);
            return bytes;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogDebug(ex, "Catalog icon {Id} could not be fetched", id);
            return null;
        }
    }
}
