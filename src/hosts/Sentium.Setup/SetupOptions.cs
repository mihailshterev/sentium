namespace Sentium.Setup;

internal sealed class SetupOptions
{
    public const string SectionName = "Setup";

    /// <summary>
    /// The Sentium checkout the wizard configures, mounted read-write: it writes <c>.env</c> there and talks to the
    /// installer script through files in its <c>.setup</c> folder.
    /// </summary>
    public string InstallDirectory { get; set; } = "/install";

    /// <summary>
    /// The one-time secret the installer script generated and put in the URL it opened; whoever presents it gets a
    /// session. Empty refuses every session.
    /// </summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>
    /// How the container reaches the host's published Caddy ports to prove the finished installation answers.
    /// </summary>
    public string HostGateway { get; set; } = "host.docker.internal";
}
