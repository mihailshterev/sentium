namespace Sentium.Identity.Features.Onboarding;

/// <param name="State">The state after the change, or the current one when it was refused.</param>
/// <param name="Error">Why an <see cref="OnboardingChangeStatus.Invalid"/> change was refused.</param>
internal sealed record OnboardingChangeResult(OnboardingChangeStatus Status, OnboardingStateDto State, string? Error = null);
