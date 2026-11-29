using System.Text.Json.Serialization;

namespace Sentium.Identity.Features.Onboarding;

[JsonConverter(typeof(JsonStringEnumConverter<OnboardingStepStatus>))]
internal enum OnboardingStepStatus
{
    Pending,
    Current,
    Completed,
    Skipped
}
