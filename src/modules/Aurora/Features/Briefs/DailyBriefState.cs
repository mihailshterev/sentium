using System.Text.Json.Serialization;

namespace Sentium.Aurora.Features.Briefs;

[JsonConverter(typeof(JsonStringEnumConverter<DailyBriefState>))]
internal enum DailyBriefState
{
    /// <summary>
    /// No brief yet today.
    /// </summary>
    Pending,

    /// <summary>
    /// A brief is being written; the content of an earlier one today, if any, is still returned.
    /// </summary>
    Generating,
    Ready
}
