using System.Text.Json.Serialization;

namespace Sentium.Orbis.Entities;

[JsonConverter(typeof(JsonStringEnumConverter<BookSource>))]
internal enum BookSource
{
    /// <summary>
    /// Copied into the books folder by hand (for example from a USB drive) and found by the library scan.
    /// </summary>
    Sideloaded,

    /// <summary>
    /// Downloaded from the Kiwix catalog by Orbis.
    /// </summary>
    Catalog
}
