namespace Sentium.Identity.Features.Onboarding;

internal sealed record OnboardingStepDto(string Id, OnboardingStepStatus Status, bool IsRequired);
