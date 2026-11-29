using System.Text.Json.Serialization;

namespace Sentium.Aurora.Contracts;

[JsonConverter(typeof(JsonStringEnumConverter<DailyBriefTone>))]
public enum DailyBriefTone
{
    Neutral,
    Good,
    Warning,
    Critical
}
