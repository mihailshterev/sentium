using System.Text.Json.Serialization;

namespace Sentium.Identity.Features.Onboarding;

[JsonConverter(typeof(JsonStringEnumConverter<OnboardingStepOutcome>))]
internal enum OnboardingStepOutcome
{
    Completed,
    Skipped
}
