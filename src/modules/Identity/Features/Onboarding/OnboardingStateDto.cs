using Sentium.Identity.Entities;

namespace Sentium.Identity.Features.Onboarding;

/// <param name="Flow"><see langword="null"/> when the user has no welcome flow at all.</param>
/// <param name="CurrentStep">The first step neither completed nor skipped; <see langword="null"/> once complete.</param>
/// <param name="Version">Sent back with every change, so a change based on a stale view is refused.</param>
internal sealed record OnboardingStateDto(
    OnboardingFlow? Flow,
    IReadOnlyList<OnboardingStepDto> Steps,
    string? CurrentStep,
    bool IsComplete,
    uint Version)
{
    public static readonly OnboardingStateDto None = new(null, [], null, IsComplete: true, Version: 0);
}
