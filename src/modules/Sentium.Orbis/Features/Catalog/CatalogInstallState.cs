using System.Text.Json.Serialization;

namespace Sentium.Orbis.Features.Catalog;

[JsonConverter(typeof(JsonStringEnumConverter<CatalogInstallState>))]
internal enum CatalogInstallState
{
    NotInstalled,

    /// <summary>
    /// This exact build is in the library.
    /// </summary>
    Installed,

    /// <summary>
    /// An older build of the same book (same name and flavour) is in the library.
    /// </summary>
    UpdateAvailable,

    /// <summary>
    /// A download of this book is queued, running or paused.
    /// </summary>
    Downloading
}
