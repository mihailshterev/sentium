namespace Sentium.Orbis;

/// <summary>
/// HTTP route prefixes for every Orbis endpoint hosted by Sentium.Web.
/// </summary>
internal static class OrbisRoutes
{
    public const string Prefix = "api/orbis";

    /// <summary>
    /// kiwix-serve runs with <c>--urlRootLocation</c> set to this path, so the links inside the pages it serves already
    /// point back through the Orbis proxy. Compose and the AppHost pass the same value.
    /// </summary>
    public const string KiwixRoot = "/" + Prefix + "/kiwix";

    /// <summary>
    /// The portal's reader route; agent answers link to articles there.
    /// </summary>
    public const string PortalReader = "/orbis/read";
}
