using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// Keeps the map place index in step with the maps folder. Maps are copied in by hand, so the folder is looked at
/// every minute (a directory listing, nothing more when nothing changed).
/// </summary>
internal sealed class MapPlaceIndexWorker(
    IServiceScopeFactory scopeFactory,
    MapPlaceIndexSignal signal,
    IOptions<OrbisOptions> options,
    TimeProvider timeProvider,
    ILogger<MapPlaceIndexWorker> logger) : BackgroundService
{
    private static readonly TimeSpan IdlePoll = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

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
                logger.LogWarning(ex, "Map place indexing paused; retrying in {Delay}", RetryDelay);
                await Task.Delay(RetryDelay, timeProvider, stoppingToken);
                continue;
            }

            if (!worked)
            {
                await signal.WaitAsync(IdlePoll, timeProvider, stoppingToken);
            }
        }
    }

    private async Task<bool> RunOnceAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        if (!await scope.ServiceProvider.GetRequiredService<LibraryGate>().IsOnAsync(ct))
        {
            return false;
        }

        return await scope.ServiceProvider.GetRequiredService<MapPlaceIndexer>().IndexNextAsync(ct);
    }
}
