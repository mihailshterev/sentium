using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;

namespace Sentium.Orbis.Features.Indexing;

/// <summary>
/// Indexes book intros in the background, one book at a time, then re-embeds intros left over from a previous
/// embedding model. A failure (typically the embedding server is down or loading) waits and retries; the checkpoint
/// means no work is lost.
/// </summary>
internal sealed class IntroIndexWorker(
    IServiceScopeFactory scopeFactory,
    IntroIndexSignal signal,
    IOptions<OrbisOptions> options,
    TimeProvider timeProvider,
    ILogger<IntroIndexWorker> logger) : BackgroundService
{
    private static readonly TimeSpan IdlePoll = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsConfigured)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            bool worked;
            try
            {
                worked = await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Intro indexing paused; retrying in {Delay}", RetryDelay);
                await Task.Delay(RetryDelay, timeProvider, stoppingToken);
                continue;
            }

            if (!worked)
            {
                await signal.WaitAsync(IdlePoll, timeProvider, stoppingToken);
            }
        }
    }

    /// <returns><see langword="true"/> when there was work, so the loop looks again right away.</returns>
    private async Task<bool> RunOnceAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        if (!await scope.ServiceProvider.GetRequiredService<LibraryGate>().IsOnAsync(ct))
        {
            return false;
        }

        var indexer = scope.ServiceProvider.GetRequiredService<IntroIndexer>();

        var book = await indexer.NextBookAsync(ct);
        if (book is not null)
        {
            await indexer.IndexAsync(book, ct);
            return true;
        }

        return await indexer.ReembedStaleBatchAsync(ct) > 0;
    }
}
