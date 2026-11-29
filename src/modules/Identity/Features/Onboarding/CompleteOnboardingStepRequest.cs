using System.ComponentModel.DataAnnotations;

namespace Sentium.Identity.Features.Onboarding;

internal sealed record CompleteOnboardingStepRequest([Required] OnboardingStepOutcome Outcome, uint Version);
