namespace Sentium.Identity.Entities;

/// <summary>
/// A user's progress through the welcome flow. Only accounts registered since onboarding exists have a row; a user
/// without one has nothing left to do, so existing installations are never sent through it.
/// </summary>
internal sealed class OnboardingProgress
{
    public Guid UserId { get; set; }

    public ApplicationUser User { get; set; } = null!;

    public OnboardingFlow Flow { get; set; }

    public List<string> CompletedSteps { get; set; } = [];

    public List<string> SkippedSteps { get; set; } = [];

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>
    /// PostgreSQL's <c>xmin</c>: two tabs advancing the same flow conflict instead of overwriting each other.
    /// </summary>
    public uint Version { get; set; }
}
