namespace Sentium.Setup.Install;

/// <summary>
/// What the installer script found on the host before starting the wizard (<c>.setup/host-facts.json</c>).
/// </summary>
/// <param name="Os">linux, darwin or windows.</param>
/// <param name="MemoryBytes">Memory available to Docker (on Docker Desktop: its VM's).</param>
/// <param name="NvidiaGpu">An NVIDIA driver answered (nvidia-smi); the GPU overlay needs it.</param>
/// <param name="BusyPorts">Ports among 80, 443 and the current choices that something other than Sentium holds.</param>
/// <param name="StackRunning">A Sentium stack is already running from this directory.</param>
internal sealed record HostFacts(
    string Os,
    string DockerVersion,
    string ComposeVersion,
    int Cpus,
    long MemoryBytes,
    long DiskFreeBytes,
    bool NvidiaGpu,
    IReadOnlyList<int> BusyPorts,
    bool StackRunning);
