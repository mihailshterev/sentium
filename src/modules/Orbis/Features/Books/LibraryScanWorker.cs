using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;
using Sentium.Orbis.Features.Indexing;
using Sentium.Orbis.Features.Maintenance;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// Scans the books folder at startup (which also writes the manifest kiwix-serve needs to start), every
/// <see cref="OrbisOptions.ScanInterval"/>, and whenever <see cref="LibraryScanSignal"/> rings, then verifies any book
/// that arrived by hand. Polling rather than a file watcher: change notifications are unreliable on bind mounts and
/// network shares.
/// </summary>
internal sealed class LibraryScanWorker(
    IServiceScopeFactory scopeFactory,
    LibraryScanSignal signal,
    IntroIndexSignal indexSignal,
    IOptions<OrbisOptions> options,
    TimeProvider timeProvider,
    ILogger<LibraryScanWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsConfigured)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            await ScanOnceAsync(stoppingToken);
            await signal.WaitAsync(options.Value.ScanInterval, timeProvider, stoppingToken);
        }
    }

    private async Task ScanOnceAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            if (!await scope.ServiceProvider.GetRequiredService<LibraryGate>().IsOnAsync(ct))
            {
                return;
            }

            var result = await scope.ServiceProvider.GetRequiredService<LibraryScanner>().ScanAsync(ct);

            // Books copied in by hand are checked before they are served; this can take minutes for a large one.
            if (await scope.ServiceProvider.GetRequiredService<BookIntegrityChecker>().VerifyPendingAsync(ct) > 0)
            {
                indexSignal.Notify();
            }

            if (result.Added + result.Updated > 0 || result.ManifestChanged)
            {
                indexSignal.Notify();
                logger.LogInformation(
                    "Library scan: {Active} active, {Added} added, {Updated} updated, {Missing} missing, {Invalid} invalid",
                    result.Active, result.Added, result.Updated, result.Missing, result.Invalid);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Library scan failed; retrying at the next interval");
        }
    }
}
