using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;
using Sentium.Orbis.Data;
using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Downloads;

/// <summary>
/// Works through the download queue one book at a time (a full Wikipedia saturates any home connection on its own).
/// A download that was running when the process stopped is queued again at startup and resumes from its partial file;
/// nothing is started while the library is switched off.
/// </summary>
internal sealed class DownloadWorker(
    IServiceScopeFactory scopeFactory,
    DownloadSignal signal,
    DownloadCancellations cancellations,
    IOptions<OrbisOptions> options,
    TimeProvider timeProvider,
    ILogger<DownloadWorker> logger) : BackgroundService
{
    private static readonly TimeSpan IdlePoll = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsConfigured)
        {
            return;
        }

        await RequeueInterruptedAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var next = await IsOnAsync(stoppingToken) ? await NextQueuedAsync(stoppingToken) : null;
            if (next is null)
            {
                await signal.WaitAsync(IdlePoll, timeProvider, stoppingToken);
                continue;
            }

            await RunAsync(next.Value, stoppingToken);

            // Switching the library off stops the transfer; it resumes from its partial file once switched on again.
            if (!await IsOnAsync(stoppingToken))
            {
                await RequeueInterruptedAsync(stoppingToken);
            }
        }
    }

    private async Task<bool> IsOnAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<LibraryGate>().IsOnAsync(ct);
    }

    private async Task RunAsync(Guid downloadId, CancellationToken stoppingToken)
    {
        using var source = cancellations.Register(downloadId, stoppingToken);
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<DownloadRunner>().RunAsync(downloadId, source.Token);
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested && !stoppingToken.IsCancellationRequested)
        {
            // Paused or cancelled from the portal; the runner already recorded it.
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Download {DownloadId} failed unexpectedly", downloadId);
            await MarkFailedAsync(downloadId, ex.Message, stoppingToken);
        }
        finally
        {
            cancellations.Unregister(downloadId);
        }
    }

    private async Task<Guid?> NextQueuedAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<OrbisDbContext>();
            return await db.Downloads
                .Where(d => d.State == DownloadState.Queued)
                .OrderBy(d => d.CreatedAt)
                .Select(d => (Guid?)d.Id)
                .FirstOrDefaultAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not read the download queue");
            return null;
        }
    }

    private async Task RequeueInterruptedAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<OrbisDbContext>();
            await db.Downloads
                .Where(d => d.State == DownloadState.Running || d.State == DownloadState.Verifying)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.State, DownloadState.Queued), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not requeue interrupted downloads");
        }
    }

    private async Task MarkFailedAsync(Guid downloadId, string reason, CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<OrbisDbContext>();
            var error = reason.Length <= OrbisLimits.ErrorMax ? reason : reason[..OrbisLimits.ErrorMax];
            await db.Downloads
                .Where(d => d.Id == downloadId && d.State != DownloadState.Cancelled && d.State != DownloadState.Paused)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.State, DownloadState.Failed).SetProperty(d => d.LastError, error), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Could not record the failure of download {DownloadId}", downloadId);
        }
    }
}
