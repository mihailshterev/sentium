using Sentium.Aurora.Entities;
using Sentium.Identity.Contracts;
using Sentium.Infrastructure.Inference;
using Sentium.Infrastructure.Security;

namespace Sentium.Aurora.Features.Briefs;

/// <summary>
/// Writes the briefs. Requested ones are generated as they arrive; every minute a sweep writes today's brief for each
/// household member whose brief time has passed and who has none yet, which also catches up after downtime. Each
/// loop generates one brief at a time, so at most two model calls are in flight. Every generation gets its own scope
/// acting as the user, so the sources see exactly what that user would.
/// </summary>
internal sealed class DailyBriefWorker(
    IServiceScopeFactory scopeFactory,
    DailyBriefQueue queue,
    TimeProvider timeProvider,
    ILogger<DailyBriefWorker> logger) : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The last local date each user's brief was found or written for, so a sweep skips them without a query.
    /// Touched only by the sweep loop.
    /// </summary>
    private readonly Dictionary<Guid, DateOnly> _settled = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.WhenAll(DrainRequestsAsync(stoppingToken), SweepPeriodicallyAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
        }
    }

    private async Task DrainRequestsAsync(CancellationToken ct)
    {
        await foreach (var userId in queue.Reader.ReadAllAsync(ct))
        {
            await GenerateAsync(userId, DailyBriefTrigger.Manual, ct);
        }
    }

    private async Task SweepPeriodicallyAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(SweepInterval, timeProvider);

        do
        {
            await SweepAsync(ct);
        }
        while (await timer.WaitForNextTickAsync(ct));
    }

    private async Task SweepAsync(CancellationToken ct)
    {
        IReadOnlyList<Guid> userIds;
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<SystemScopeContext>().Activate();
            userIds = await scope.ServiceProvider.GetRequiredService<IUserDirectory>().GetHouseholdIdsAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Daily Brief sweep could not list the household; retrying in a minute");
            return;
        }

        foreach (var userId in userIds)
        {
            await SweepUserAsync(userId, ct);
        }
    }

    private async Task SweepUserAsync(Guid userId, CancellationToken ct)
    {
        // A scheduled brief nobody is waiting for; one asked for on the Home page keeps interactive priority.
        using var priority = InferencePriority.Background();
        try
        {
            await using var scope = CreateUserScope(userId);
            var services = scope.ServiceProvider;

            var timing = await services.GetRequiredService<DailyBriefSettingsReader>().GetAsync(userId, ct);
            var today = timing.LocalDate(timeProvider.GetUtcNow());
            if (_settled.GetValueOrDefault(userId) == today || !timing.IsDue(timeProvider.GetUtcNow()))
            {
                return;
            }

            if (!await services.GetRequiredService<DailyBriefStore>().ExistsAsync(userId, today, ct))
            {
                await services.GetRequiredService<DailyBriefGenerator>().GenerateAsync(userId, DailyBriefTrigger.Scheduled, ct);
            }

            _settled[userId] = today;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Scheduled Daily Brief for {UserId} failed; retrying in a minute", userId);
        }
    }

    private async Task GenerateAsync(Guid userId, DailyBriefTrigger trigger, CancellationToken ct)
    {
        try
        {
            await using var scope = CreateUserScope(userId);
            await scope.ServiceProvider.GetRequiredService<DailyBriefGenerator>().GenerateAsync(userId, trigger, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Requested Daily Brief for {UserId} failed", userId);
        }
    }

    /// <summary>
    /// A scope acting as <paramref name="userId"/>; the identity is set before anything else is resolved from it.
    /// </summary>
    private AsyncServiceScope CreateUserScope(Guid userId)
    {
        var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemScopeContext>().ActAs(userId);
        return scope;
    }
}
