namespace Sentium.AppHost.Config;

/// <summary>
/// kiwix-serve for the Orbis library. Under Aspire Sentium.Web runs on the host, so both share a host directory:
/// Sentium.Web writes it, kiwix-serve reads it through a read-only bind mount. Mirrors <c>docker-compose.orbis.yml</c>.
/// </summary>
internal static class OrbisConfig
{
    /// <summary>
    /// Set to <c>false</c> (e.g. <c>Orbis__Enabled=false</c> or user secrets) to run without the library; the portal
    /// then says it is not set up and assistants get no library tools.
    /// </summary>
    public const string EnabledKey = "Orbis:Enabled";

    /// <summary>
    /// Host directory for the books. Defaults to <c>.orbis/</c> at the repository root (git- and docker-ignored).
    /// </summary>
    public const string LibraryKey = "Orbis:Library";

    public const string DefaultLibrary = "../../../.orbis";
    public const string ContainerLibraryPath = "/orbis";
    public const string ManifestPath = ContainerLibraryPath + "/library.xml";

    public const string Registry = "ghcr.io";
    public const string Image = "kiwix/kiwix-serve";

    // Pinned by digest. After an upgrade, re-check search (format=xml), /suggest, the dateless aliases and that a
    // missing library.xml still makes it exit (Sentium.Web writes the file at startup).
    public const string Tag = "3.8.2";
    public const string Digest = "e478554a9920412eeb5ce1d73f24e4b28445ebed233187cdd03c623c32be46a5";
    public const int ContainerPort = 8080;
    public const int HostPort = 8094;

    /// <summary>
    /// Must match <c>OrbisRoutes.KiwixRoot</c> in the Orbis module.
    /// </summary>
    public const string UrlRoot = "/api/orbis/kiwix";
}
