namespace Sentium.Aurora.Contracts;

/// <param name="Link">A portal path (starting with <c>/</c>) the item opens; anything else is dropped.</param>
public sealed record DailyBriefItem(string Text, DailyBriefTone Tone = DailyBriefTone.Neutral, string? Detail = null, string? Link = null);
