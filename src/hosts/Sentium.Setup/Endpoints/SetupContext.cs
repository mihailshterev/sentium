using Sentium.Setup.Configuration;
using Sentium.Setup.Install;

namespace Sentium.Setup.Endpoints;

/// <summary>
/// Everything the wizard needs to start: what the host offers, the answers to pre-fill and what already exists.
/// </summary>
/// <param name="Reconfigure">A <c>.env</c> exists: its secrets are kept and its values pre-fill the answers.</param>
/// <param name="HostFacts"><see langword="null"/> when the script has not written them (an old or manual start).</param>
/// <param name="KeptSecrets">Secrets that already have a value and will never be replaced.</param>
internal sealed record SetupContext(
    bool Reconfigure,
    HostFacts? HostFacts,
    SetupConfig Config,
    IReadOnlyList<string> Models,
    IReadOnlyList<string> KeptSecrets,
    bool InstallRunning);
