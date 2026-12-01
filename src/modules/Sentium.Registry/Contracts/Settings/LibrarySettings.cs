using System.ComponentModel.DataAnnotations;
using Sentium.Core.Constants;

namespace Sentium.Registry.Contracts.Settings;

/// <summary>
/// The Orbis offline library, managed by Sovereigns: whether it is on, how often books are verified, and how downloads
/// behave. Nothing here reaches the internet on its own: the catalog is refreshed and updates are downloaded only when a
/// Sovereign asks.
/// </summary>
[SettingsGroup(
    SettingsKeys.Library,
    SettingsScope.Household,
    "library",
    "Offline library",
    "The offline library, its integrity checks and its downloads.",
    Order = 6)]
public sealed class LibrarySettings
{
    /// <summary>
    /// Off pauses the whole library (pages, search, assistant tools, scans, downloads, indexing and checks) without
    /// touching the books on disk.
    /// </summary>
    [Setting(
        "Offline library on",
        "When off, the Library and Map pages, library search and the assistants' library tools are switched off, and nothing is scanned, downloaded, indexed or verified. The books stay on disk.",
        Keywords = ["library", "orbis", "kiwix", "wikipedia", "offline", "enable", "disable"])]
    public bool Enabled { get; set; } = true;

    [Setting(
        "Verify books every",
        "How often each book's built-in checksum is verified, to catch disk errors before an outage does.",
        Keywords = ["library", "checksum", "integrity", "bit rot", "verify"],
        Unit = "days")]
    [Range(1, 365)]
    public int IntegrityCheckIntervalDays { get; set; } = 30;

    [Setting(
        "Download speed limit",
        "Caps downloads so a 100 GB book does not saturate the connection. 0 means no limit.",
        Keywords = ["library", "download", "bandwidth", "speed"],
        Unit = "Mbit/s")]
    [Range(0, 10_000)]
    public int MaxDownloadMbps { get; set; }

    [Setting(
        "Keep previous versions",
        "How many older builds of each book stay on disk after an update has been verified and swapped in.",
        Keywords = ["library", "update", "versions", "disk"])]
    [Range(0, 5)]
    public int KeepPreviousVersions { get; set; }
}
