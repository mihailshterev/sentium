using Sentium.Aurora.Contracts;
using Sentium.Core.Common;

namespace Sentium.Aurora.Entities;

/// <summary>
/// One user's brief for one local day. Regenerating rewrites the same row.
/// </summary>
internal sealed class DailyBrief : IUserOwned
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public DateOnly Date { get; set; }

    public DailyBriefStatus Status { get; set; }

    public DailyBriefTrigger Trigger { get; set; }

    /// <summary>
    /// The model's summary; <see langword="null"/> when inference was unavailable and only the sections are shown.
    /// </summary>
    public string? Narrative { get; set; }

    public IReadOnlyList<DailyBriefSection> Sections { get; set; } = [];

    public DateTimeOffset ClaimedAt { get; set; }

    /// <summary>
    /// When the content was last saved; <see langword="null"/> until the first generation finishes.
    /// </summary>
    public DateTimeOffset? GeneratedAt { get; set; }
}
