using Sentium.Identity.Entities;

namespace Sentium.Identity.Features.Onboarding;

/// <summary>
/// The welcome flow's rules, free of storage: which step is current, which may change, and what a change does.
/// </summary>
internal static class OnboardingProgression
{
    public static OnboardingStateDto ToState(OnboardingProgress progress)
    {
        var current = CurrentStep(progress);
        var steps = OnboardingSteps.For(progress.Flow)
            .Select(step => new OnboardingStepDto(step, StatusOf(progress, step, current), OnboardingSteps.IsRequired(step)))
            .ToArray();

        return new OnboardingStateDto(progress.Flow, steps, current, progress.CompletedAt is not null, progress.Version);
    }

    public static string? CurrentStep(OnboardingProgress progress)
    {
        if (progress.CompletedAt is not null)
        {
            return null;
        }

        return OnboardingSteps.For(progress.Flow).FirstOrDefault(step => !IsFinished(progress, step));
    }

    /// <summary>
    /// Whether recording <paramref name="outcome"/> would change nothing.
    /// </summary>
    public static bool AlreadyHas(OnboardingProgress progress, string step, OnboardingStepOutcome outcome)
    {
        var list = outcome == OnboardingStepOutcome.Completed ? progress.CompletedSteps : progress.SkippedSteps;
        return list.Contains(step);
    }

    /// <returns>Why the change is refused, or <see langword="null"/> when it is allowed.</returns>
    public static string? Validate(OnboardingProgress progress, string step, OnboardingStepOutcome outcome)
    {
        if (!OnboardingSteps.For(progress.Flow).Contains(step))
        {
            return $"'{step}' is not a step of this welcome flow.";
        }

        if (outcome == OnboardingStepOutcome.Skipped && OnboardingSteps.IsRequired(step))
        {
            return $"'{step}' cannot be skipped.";
        }

        if (!IsFinished(progress, step) && step != CurrentStep(progress))
        {
            return $"'{step}' is not reachable yet: finish the steps before it first.";
        }

        return null;
    }

    /// <summary>
    /// Records the outcome (call <see cref="Validate"/> first) and completes the flow once no step is left.
    /// </summary>
    public static void Apply(OnboardingProgress progress, string step, OnboardingStepOutcome outcome, DateTimeOffset now)
    {
        // New lists, not in-place edits, so the change tracker always sees the arrays change.
        var completed = progress.CompletedSteps.Where(s => s != step).ToList();
        var skipped = progress.SkippedSteps.Where(s => s != step).ToList();
        (outcome == OnboardingStepOutcome.Completed ? completed : skipped).Add(step);

        progress.CompletedSteps = completed;
        progress.SkippedSteps = skipped;

        if (progress.CompletedAt is null && CurrentStep(progress) is null)
        {
            progress.CompletedAt = now;
        }
    }

    public static void Finish(OnboardingProgress progress, DateTimeOffset now)
    {
        var remaining = OnboardingSteps.For(progress.Flow).Where(step => !IsFinished(progress, step));
        progress.SkippedSteps = [.. progress.SkippedSteps, .. remaining];
        progress.CompletedAt ??= now;
    }

    public static OnboardingProgress Start(Guid userId, OnboardingFlow flow, DateTimeOffset now)
    {
        // A Sovereign's flow starts after the account step: the account exists, so the installation is claimed.
        return new OnboardingProgress
        {
            UserId = userId,
            Flow = flow,
            CompletedSteps = flow == OnboardingFlow.Sovereign ? [OnboardingSteps.Account] : [],
            SkippedSteps = [],
            StartedAt = now,
        };
    }

    private static bool IsFinished(OnboardingProgress progress, string step)
    {
        return progress.CompletedSteps.Contains(step) || progress.SkippedSteps.Contains(step);
    }

    private static OnboardingStepStatus StatusOf(OnboardingProgress progress, string step, string? current)
    {
        if (progress.CompletedSteps.Contains(step))
        {
            return OnboardingStepStatus.Completed;
        }

        if (progress.SkippedSteps.Contains(step))
        {
            return OnboardingStepStatus.Skipped;
        }

        return step == current ? OnboardingStepStatus.Current : OnboardingStepStatus.Pending;
    }
}
