namespace Sentium.Setup.Endpoints;

/// <param name="Errors">Validation errors; nothing was written.</param>
/// <param name="Id">The apply request the script will pick up.</param>
/// <param name="Busy">An installation is still running; nothing was written.</param>
internal sealed record ApplyOutcome(Dictionary<string, string[]>? Errors, string? Id, bool Busy)
{
    public static readonly ApplyOutcome StillRunning = new(null, null, Busy: true);

    public static ApplyOutcome Invalid(Dictionary<string, string[]> errors) => new(errors, null, Busy: false);

    public static ApplyOutcome Requested(string id) => new(null, id, Busy: false);
}
