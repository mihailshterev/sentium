using Sentium.Identity.Entities;

namespace Sentium.Identity.Features.Onboarding;

internal interface IOnboardingService
{
    /// <summary>
    /// The user's welcome flow; <see cref="OnboardingStateDto.None"/> when they have none (already complete).
    /// </summary>
    Task<OnboardingStateDto> GetAsync(Guid userId, CancellationToken ct = default);

    /// <summary>
    /// Records a step's outcome. Repeating an outcome the step already has succeeds whatever the version, so a retry
    /// after a lost response is safe; only the current step and finished ones may be changed.
    /// </summary>
    Task<OnboardingChangeResult> CompleteStepAsync(
        Guid userId,
        string step,
        OnboardingStepOutcome outcome,
        uint version,
        CancellationToken ct = default);

    /// <summary>
    /// Ends the flow early: every step not yet finished is recorded as skipped.
    /// </summary>
    Task<OnboardingChangeResult> FinishAsync(Guid userId, uint version, CancellationToken ct = default);

    /// <summary>
    /// Starts the flow over, keeping the claimed account step of a Sovereign.
    /// </summary>
    Task<OnboardingStateDto> RestartAsync(Guid userId, OnboardingFlow flow, CancellationToken ct = default);

    /// <summary>
    /// Adds the flow for a new account to the change tracker; the caller saves it with the account.
    /// </summary>
    void Begin(ApplicationUser user, OnboardingFlow flow);
}
