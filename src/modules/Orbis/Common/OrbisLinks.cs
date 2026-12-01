using System.Globalization;

namespace Sentium.Orbis.Common;

/// <summary>
/// Portal links to library articles: <c>/orbis/read/{slug}/{path}#{anchor}</c>. The slug outlives book updates, so a
/// link in an old answer keeps working after the book is replaced by a newer build.
/// </summary>
internal static class OrbisLinks
{
    private const string MapPath = "/map";
    private const int MapZoom = 12;

    public static string Article(string slug, string path, string? anchor = null)
    {
        var link = $"{OrbisRoutes.PortalReader}/{Uri.EscapeDataString(slug)}/{EscapePath(path)}";
        return string.IsNullOrEmpty(anchor) ? link : $"{link}#{Uri.EscapeDataString(anchor)}";
    }

    /// <summary>
    /// The offline map centred on a point, at a zoom that shows a town and its surroundings.
    /// </summary>
    public static string Map(double latitude, double longitude, int zoom = MapZoom)
        => string.Create(CultureInfo.InvariantCulture, $"{MapPath}?lat={latitude:0.#####}&lon={longitude:0.#####}&z={zoom}");

    public static string EscapePath(string path)
        => string.Join('/', path.Split('/').Select(Uri.EscapeDataString));
}
