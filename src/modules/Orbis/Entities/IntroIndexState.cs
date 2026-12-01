using System.Text.Json.Serialization;

namespace Sentium.Orbis.Entities;

[JsonConverter(typeof(JsonStringEnumConverter<IntroIndexState>))]
internal enum IntroIndexState
{
    Pending,
    Running,
    Completed,

    /// <summary>
    /// The archive uses a compression Orbis cannot read (xz, pre-2021); kiwix still serves and searches it.
    /// </summary>
    Unsupported,

    /// <summary>
    /// The archive could not be read; <see cref="IntroIndexProgress.LastError"/> says why.
    /// </summary>
    Failed
}
