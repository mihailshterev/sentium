using Microsoft.Extensions.Options;
using Sentium.Orbis.Common;

namespace Sentium.Orbis.Features.Maintenance;

/// <summary>
/// The library's housekeeping, every <see cref="OrbisOptions.MaintenanceInterval"/> while the library is on: verify one
/// book whose integrity check is due. It never reaches the internet: the catalog is refreshed and updates are
/// downloaded only when a Sovereign asks.
/// </summary>
internal sealed class LibraryMaintenanceWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<OrbisOptions> options,
    TimeProvider timeProvider,
    ILogger<LibraryMaintenanceWorker> logger) : BackgroundService
{
    /// <summary>
    /// Lets startup (migrations, the first library scan) finish before the first pass reads disks and the network.
    /// </summary>
    private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsConfigured)
        {
            return;
        }

        await Task.Delay(StartupDelay, timeProvider, stoppingToken);

        using var timer = new PeriodicTimer(options.Value.MaintenanceInterval, timeProvider);
        do
        {
            await RunPassAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task RunPassAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var services = scope.ServiceProvider;
            if (!await services.GetRequiredService<LibraryGate>().IsOnAsync(ct))
            {
                return;
            }

            var settings = await services.GetRequiredService<LibrarySettingsReader>().GetAsync(ct);
            await services.GetRequiredService<BookIntegrityChecker>().VerifyNextDueAsync(TimeSpan.FromDays(settings.IntegrityCheckIntervalDays), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogError(ex, "Library maintenance failed; retrying at the next pass");
        }
    }
}
