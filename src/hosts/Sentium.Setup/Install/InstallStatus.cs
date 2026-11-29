using System.Text.Json.Serialization;

namespace Sentium.Setup.Install;

/// <summary>
/// The script's report on the last <c>docker compose up</c> (<c>.setup/install.json</c>).
/// </summary>
/// <param name="Id">The apply request it answers.</param>
/// <param name="State">running, succeeded or failed.</param>
internal sealed record InstallStatus(string Id, string State, int? ExitCode, DateTimeOffset? StartedAt, DateTimeOffset? FinishedAt)
{
    public const string Running = "running";
    public const string Succeeded = "succeeded";

    [JsonIgnore]
    public bool IsRunning => State == Running;

    [JsonIgnore]
    public bool IsSucceeded => State == Succeeded;
}
