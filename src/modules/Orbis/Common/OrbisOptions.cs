namespace Sentium.Orbis.Common;

/// <summary>
/// Where the library lives. Orbis is off (its tools are not offered and its pages say it is not set up) until both
/// the kiwix-serve endpoint and the library directory are configured; the Compose overlay
/// <c>docker-compose.orbis.yml</c> and the AppHost set them.
/// </summary>
internal sealed class OrbisOptions
{
    public const string SectionName = "Orbis";

    public Uri? KiwixEndpoint { get; set; }

    /// <summary>
    /// The library directory shared with kiwix-serve (read-write here, read-only there).
    /// </summary>
    public string LibraryPath { get; set; } = string.Empty;

    public TimeSpan ScanInterval { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>
    /// The Kiwix OPDS v2 catalog root. Only its host and the download mirrors it lists are ever contacted.
    /// </summary>
    public Uri CatalogUrl { get; set; } = new("https://opds.library.kiwix.org/catalog/v2/");

    /// <summary>
    /// Only HTTPS download mirrors are used. Tests serving books from a local HTTP stub turn it off.
    /// </summary>
    public bool RequireHttpsMirrors { get; set; } = true;

    /// <summary>
    /// How often the maintenance pass (the next due integrity check) runs.
    /// </summary>
    public TimeSpan MaintenanceInterval { get; set; } = TimeSpan.FromHours(1);

    public bool IsConfigured => KiwixEndpoint is not null && !string.IsNullOrWhiteSpace(LibraryPath);
}
