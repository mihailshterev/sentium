using Sentium.Setup.Install;

namespace Sentium.Setup.Endpoints;

/// <param name="Pending">An apply request the script has not picked up yet.</param>
/// <param name="Install"><see langword="null"/> before the first <c>docker compose up</c>.</param>
/// <param name="RootCaFingerprint">SHA-256 of the installation's root certificate, once Caddy created it.</param>
internal sealed record SetupProgress(
    bool Pending,
    InstallStatus? Install,
    IReadOnlyList<string> Log,
    IReadOnlyList<string> ModelsLog,
    IReadOnlyList<ComposeServiceStatus> Services,
    string? RootCaFingerprint,
    Readiness? Readiness,
    bool Finished);
