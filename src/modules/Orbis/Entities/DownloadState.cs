using System.Text.Json.Serialization;

namespace Sentium.Orbis.Entities;

[JsonConverter(typeof(JsonStringEnumConverter<DownloadState>))]
internal enum DownloadState
{
    Queued,
    Running,

    /// <summary>
    /// Fully transferred; its SHA-256 is being checked before the file gets its final name.
    /// </summary>
    Verifying,

    /// <summary>
    /// Stopped by a Sovereign; the partial file is kept and the transfer resumes where it stopped.
    /// </summary>
    Paused,

    Completed,

    /// <summary>
    /// Gave up after its retries (or the disk is full); <see cref="BookDownload.LastError"/> says why. The partial file
    /// is kept, so a retry resumes.
    /// </summary>
    Failed,

    Cancelled
}
