namespace Sentium.Aurora.Entities;

internal enum DailyBriefStatus
{
    /// <summary>
    /// Claimed by a generation; a Brief generated before keeps its content until the new one is saved.
    /// </summary>
    Generating,
    Ready
}
