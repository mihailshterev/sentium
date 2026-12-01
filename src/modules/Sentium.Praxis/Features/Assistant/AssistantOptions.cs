using System.ComponentModel.DataAnnotations;

namespace Sentium.Praxis.Features.Assistant;

/// <summary>
/// The <c>Assistant</c> configuration section.
/// </summary>
internal sealed class AssistantOptions
{
    public const string SectionName = "Assistant";

    public TimeSpan TurnTimeout { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Turns run at the same time. Their model calls still share the inference server's slots through
    /// <c>InferenceGate</c>; a higher number only lets turns that are busy with tools (code runs, searches) progress.
    /// </summary>
    [Range(1, 64)]
    public int MaxConcurrentTurns { get; set; } = 8;

    /// <summary>
    /// Queued and running turns one user may have at once; more are refused (429) rather than queued without bound.
    /// </summary>
    [Range(1, 64)]
    public int MaxActiveTurnsPerUser { get; set; } = 4;
}
