using Microsoft.EntityFrameworkCore;
using Sentium.Identity.Data;
using Sentium.Identity.Entities;
using Sentium.Infrastructure.Realtime;

namespace Sentium.Identity.Features.Onboarding;

internal sealed class OnboardingService(
    IdentityDbContext dbContext,
    IRealtimePublisher realtime,
    TimeProvider timeProvider) : IOnboardingService
{
    public async Task<OnboardingStateDto> GetAsync(Guid userId, CancellationToken ct = default)
    {
        var progress = await dbContext.OnboardingProgress.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);
        return progress is null ? OnboardingStateDto.None : OnboardingProgression.ToState(progress);
    }

    public async Task<OnboardingChangeResult> CompleteStepAsync(
        Guid userId,
        string step,
        OnboardingStepOutcome outcome,
        uint version,
        CancellationToken ct = default)
    {
        var progress = await dbContext.OnboardingProgress.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (progress is null)
        {
            return new OnboardingChangeResult(OnboardingChangeStatus.NotFound, OnboardingStateDto.None);
        }

        if (OnboardingProgression.AlreadyHas(progress, step, outcome))
        {
            return Succeeded(progress);
        }

        if (OnboardingProgression.Validate(progress, step, outcome) is { } error)
        {
            return new OnboardingChangeResult(OnboardingChangeStatus.Invalid, OnboardingProgression.ToState(progress), error);
        }

        if (progress.Version != version)
        {
            return Conflict(progress);
        }

        OnboardingProgression.Apply(progress, step, outcome, timeProvider.GetUtcNow());
        return await SaveAsync(progress, ct);
    }

    public async Task<OnboardingChangeResult> FinishAsync(Guid userId, uint version, CancellationToken ct = default)
    {
        var progress = await dbContext.OnboardingProgress.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (progress is null)
        {
            return new OnboardingChangeResult(OnboardingChangeStatus.NotFound, OnboardingStateDto.None);
        }

        if (progress.CompletedAt is not null)
        {
            return Succeeded(progress);
        }

        if (progress.Version != version)
        {
            return Conflict(progress);
        }

        OnboardingProgression.Finish(progress, timeProvider.GetUtcNow());
        return await SaveAsync(progress, ct);
    }

    public async Task<OnboardingStateDto> RestartAsync(Guid userId, OnboardingFlow flow, CancellationToken ct = default)
    {
        var restarted = OnboardingProgression.Start(userId, flow, timeProvider.GetUtcNow());

        var existing = await dbContext.OnboardingProgress.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (existing is null)
        {
            dbContext.OnboardingProgress.Add(restarted);
        }
        else
        {
            existing.Flow = restarted.Flow;
            existing.CompletedSteps = restarted.CompletedSteps;
            existing.SkippedSteps = restarted.SkippedSteps;
            existing.StartedAt = restarted.StartedAt;
            existing.CompletedAt = null;
        }

        // Last writer wins: restarting is an explicit "start over", so a concurrent step change is not worth keeping.
        await dbContext.SaveChangesAsync(ct);
        var saved = existing ?? restarted;
        Notify(userId);
        return OnboardingProgression.ToState(saved);
    }

    public void Begin(ApplicationUser user, OnboardingFlow flow)
    {
        ArgumentNullException.ThrowIfNull(user);
        dbContext.OnboardingProgress.Add(OnboardingProgression.Start(user.Id, flow, timeProvider.GetUtcNow()));
    }

    private async Task<OnboardingChangeResult> SaveAsync(OnboardingProgress progress, CancellationToken ct)
    {
        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another tab saved between our read and write: answer with what is stored now.
            dbContext.ChangeTracker.Clear();
            var current = await dbContext.OnboardingProgress.AsNoTracking().FirstAsync(p => p.UserId == progress.UserId, ct);
            return Conflict(current);
        }

        Notify(progress.UserId);
        return Succeeded(progress);
    }

    private void Notify(Guid userId)
    {
        realtime.Publish(new RealtimeEvent(RealtimeTopics.Onboarding, RealtimeAudience.User(userId)));
    }

    private static OnboardingChangeResult Succeeded(OnboardingProgress progress)
    {
        return new OnboardingChangeResult(OnboardingChangeStatus.Succeeded, OnboardingProgression.ToState(progress));
    }

    private static OnboardingChangeResult Conflict(OnboardingProgress progress)
    {
        return new OnboardingChangeResult(OnboardingChangeStatus.Conflict, OnboardingProgression.ToState(progress));
    }
}
