using System.Net;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sentium.Nuntius.Contracts;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;
using Sentium.Orbis.Features.Books;

namespace Sentium.Orbis.Features.Downloads;

/// <summary>
/// Runs one download to the end: reads the metalink, checks free disk space, streams to <c>.part</c> with HTTP range
/// resume across mirrors and retries, verifies the SHA-256, gives the file its final name and has the scanner add it.
/// A stall (no bytes for <see cref="StallTimeout"/>) counts as a failed attempt, so a dead mirror cannot hang the queue.
/// </summary>
internal sealed class DownloadRunner(
    OrbisDbContext db,
    IHttpClientFactory httpClientFactory,
    LibraryScanner scanner,
    LibraryPruner pruner,
    LibrarySettingsReader settingsReader,
    LibraryNotifier notifier,
    LibraryEvents events,
    IOptions<OrbisOptions> options,
    TimeProvider timeProvider,
    ILogger<DownloadRunner> logger)
{
    public const string HttpClientName = "orbis-downloads";

    private const int MaxRounds = 5;
    private const int BufferSize = 1024 * 1024;

    /// <summary>
    /// Free space kept beyond the download itself, so a full library disk does not take the database or kiwix down.
    /// </summary>
    private const long DiskMargin = 2L * 1024 * 1024 * 1024;

    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(90);
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(2);

    public async Task RunAsync(Guid downloadId, CancellationToken ct)
    {
        var download = await db.Downloads.FirstOrDefaultAsync(d => d.Id == downloadId, ct);
        if (download is null || download.State != DownloadState.Queued)
        {
            return;
        }

        download.State = DownloadState.Running;
        download.Attempts++;
        await SaveAsync(download, ct);

        try
        {
            await TransferAndInstallAsync(download, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            await OnStoppedAsync(download);
            throw;
        }
        catch (DownloadFailedException ex)
        {
            await FailAsync(download, ex.Message, ex.Severity, CancellationToken.None);
        }
    }

    private async Task TransferAndInstallAsync(BookDownload download, CancellationToken ct)
    {
        var meta4 = await FetchMeta4Async(download, ct);
        download.FileName = meta4.Name;
        download.Sha256 = meta4.Sha256;
        download.TotalBytes = meta4.Size;
        await SaveAsync(download, ct);

        var paths = new OrbisPaths(options.Value.LibraryPath);
        Directory.CreateDirectory(paths.Books);
        var target = paths.BookFile(meta4.Name);
        var part = target + OrbisPaths.PartialExtension;

        if (File.Exists(target))
        {
            throw new DownloadFailedException($"{meta4.Name} is already in the books folder.", NotificationSeverity.Info);
        }

        EnsureDiskSpace(paths, part, meta4.Size);

        var settings = await settingsReader.GetAsync(ct);
        await TransferAsync(download, meta4, part, settings.MaxDownloadMbps, ct);

        download.State = DownloadState.Verifying;
        await SaveAsync(download, ct);

        if (!await HasChecksumAsync(part, meta4.Sha256, ct))
        {
            File.Delete(part);
            throw new DownloadFailedException("The downloaded file did not match its checksum and was discarded; resume to download it again.", NotificationSeverity.Warning);
        }

        File.Move(part, target);
        await InstallAsync(download, target, ct);
    }

    private async Task InstallAsync(BookDownload download, string target, CancellationToken ct)
    {
        await scanner.ScanAsync(ct);

        // Its SHA-256 already matched, so it needs no second check before it is served: mark it and scan again.
        var book = await db.Books.FirstOrDefaultAsync(b => b.FileName == download.FileName, ct);
        if (book is not null)
        {
            book.Source = BookSource.Catalog;
            book.LastVerifiedAt = timeProvider.GetUtcNow();
            await db.SaveChangesAsync(ct);
            await scanner.ScanAsync(ct);
        }

        download.State = DownloadState.Completed;
        download.CompletedAt = timeProvider.GetUtcNow();
        download.DownloadedBytes = download.TotalBytes;
        download.LastError = null;
        await SaveAsync(download, ct);

        var settings = await settingsReader.GetAsync(ct);
        await pruner.PruneAsync(settings.KeepPreviousVersions, ct);

        logger.LogInformation("Downloaded and verified {FileName} into the library", Path.GetFileName(target));
        var active = book?.Status == BookStatus.Active;
        await notifier.NotifyAsync(
            NotificationSeverity.Info,
            download.IsUpdate ? $"{download.Title} was updated" : $"{download.Title} is in the library",
            active
                ? $"{download.FileName} was downloaded, verified and is now served offline."
                : $"{download.FileName} was downloaded and verified, but a newer build of the book is already served.",
            $"download:{download.Id}",
            ct);
    }

    private async Task<Meta4File> FetchMeta4Async(BookDownload download, CancellationToken ct)
    {
        try
        {
            var client = httpClientFactory.CreateClient(HttpClientName);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(StallTimeout);

            var xml = await client.GetStringAsync(download.Meta4Url, timeout.Token);
            return Meta4Parser.Parse(xml, options.Value.RequireHttpsMirrors) ?? throw new DownloadFailedException("The book's metalink could not be read.", NotificationSeverity.Warning);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            throw new DownloadFailedException("The download servers could not be reached (offline?); resume to try again.", NotificationSeverity.Warning, ex);
        }
    }

    private static void EnsureDiskSpace(OrbisPaths paths, string part, long size)
    {
        var have = File.Exists(part) ? new FileInfo(part).Length : 0;
        var free = new DriveInfo(Path.GetFullPath(paths.Books)).AvailableFreeSpace;
        var needed = Math.Max(0, size - have) + DiskMargin;

        if (free < needed)
        {
            throw new DownloadFailedException(
                $"Not enough free disk space: the download needs {Gigabytes(needed)} GB but only {Gigabytes(free)} GB are free.",
                NotificationSeverity.Critical);
        }
    }

    private async Task TransferAsync(BookDownload download, Meta4File meta4, string part, int maxMbps, CancellationToken ct)
    {
        var limiter = new BandwidthLimiter(maxMbps, timeProvider);
        Exception? lastError = null;

        for (var round = 0; round < MaxRounds; round++)
        {
            foreach (var mirror in meta4.Mirrors)
            {
                var have = File.Exists(part) ? new FileInfo(part).Length : 0;
                if (have > meta4.Size)
                {
                    File.Delete(part);
                    have = 0;
                }

                if (have == meta4.Size)
                {
                    return;
                }

                try
                {
                    await TransferFromAsync(download, mirror, part, have, meta4.Size, limiter, ct);
                    if (new FileInfo(part).Length == meta4.Size)
                    {
                        return;
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException && !ct.IsCancellationRequested)
                {
                    lastError = ex;
                    logger.LogInformation("Download of {FileName} from {Host} stopped ({Reason}); trying the next mirror", meta4.Name, mirror.Host, ex.Message);
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(Math.Min(300, 15 * Math.Pow(2, round))), timeProvider, ct);
        }

        throw new DownloadFailedException(
            $"Every mirror failed ({lastError?.Message ?? "no data"}); the part already downloaded is kept, so resuming continues from there.",
            NotificationSeverity.Warning,
            lastError);
    }

    private async Task TransferFromAsync(BookDownload download, Uri mirror, string part, long offset, long size, BandwidthLimiter limiter, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, mirror);
        if (offset > 0)
        {
            request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(offset, null);
        }

        using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        stall.CancelAfter(StallTimeout);

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stall.Token);

        // A mirror that ignores the range sends the whole file: start over rather than append it.
        var append = offset > 0 && response.StatusCode == HttpStatusCode.PartialContent;
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"HTTP {(int)response.StatusCode}", null, response.StatusCode);
        }

        await using var source = await response.Content.ReadAsStreamAsync(stall.Token);
        await using var file = new FileStream(part, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, BufferSize, FileOptions.Asynchronous);

        var buffer = new byte[BufferSize];
        var written = append ? offset : 0;
        var lastReport = timeProvider.GetTimestamp();

        while (written < size)
        {
            stall.CancelAfter(StallTimeout);
            var read = await source.ReadAsync(buffer, stall.Token);
            if (read == 0)
            {
                break;
            }

            await file.WriteAsync(buffer.AsMemory(0, read), ct);
            written += read;
            await limiter.ThrottleAsync(read, ct);

            if (timeProvider.GetElapsedTime(lastReport) >= ProgressInterval)
            {
                lastReport = timeProvider.GetTimestamp();
                download.DownloadedBytes = written;
                await SaveAsync(download, ct);
            }
        }

        await file.FlushAsync(ct);
        download.DownloadedBytes = written;
        await SaveAsync(download, ct);
    }

    private static async Task<bool> HasChecksumAsync(string path, string expected, CancellationToken ct)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize, FileOptions.SequentialScan | FileOptions.Asynchronous);
        var hash = await SHA256.HashDataAsync(stream, ct);
        return string.Equals(Convert.ToHexStringLower(hash), expected, StringComparison.Ordinal);
    }

    /// <summary>
    /// Stopped by a pause, a cancel or shutdown. A cancel deletes the partial file; shutdown leaves the download
    /// running in the table, and the worker resumes it on the next start.
    /// </summary>
    private async Task OnStoppedAsync(BookDownload download)
    {
        db.ChangeTracker.Clear();
        var current = await db.Downloads.AsNoTracking().FirstOrDefaultAsync(d => d.Id == download.Id, CancellationToken.None);
        if (current?.State == DownloadState.Cancelled && current.FileName is not null)
        {
            var part = new OrbisPaths(options.Value.LibraryPath).BookFile(current.FileName) + OrbisPaths.PartialExtension;
            if (File.Exists(part))
            {
                File.Delete(part);
            }
        }

        events.Changed();
    }

    private async Task FailAsync(BookDownload download, string reason, NotificationSeverity severity, CancellationToken ct)
    {
        logger.LogWarning("Download of {Title} failed: {Reason}", download.Title, reason);

        download.State = DownloadState.Failed;
        download.LastError = reason.Length <= OrbisLimits.ErrorMax ? reason : reason[..OrbisLimits.ErrorMax];
        await SaveAsync(download, ct);

        await notifier.NotifyAsync(severity, $"Download of {download.Title} failed", reason, $"download:{download.Id}", ct);
    }

    private async Task SaveAsync(BookDownload download, CancellationToken ct)
    {
        download.UpdatedAt = timeProvider.GetUtcNow();
        await db.SaveChangesAsync(ct);
        events.Changed();
    }

    private static string Gigabytes(long bytes) => (bytes / (1024d * 1024 * 1024)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
}
