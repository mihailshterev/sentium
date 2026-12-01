namespace Sentium.Aurora.Contracts;

/// <param name="Key">A stable id for the section, such as <c>timeline</c>.</param>
public sealed record DailyBriefSection(string Key, string Title, IReadOnlyList<DailyBriefItem> Items);
