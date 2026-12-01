using System.Text.Json.Serialization;

namespace Sentium.Identity.Entities;

[JsonConverter(typeof(JsonStringEnumConverter<OnboardingFlow>))]
internal enum OnboardingFlow
{
    Sovereign,
    Member
}
