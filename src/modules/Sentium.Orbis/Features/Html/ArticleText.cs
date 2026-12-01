namespace Sentium.Orbis.Features.Html;

/// <summary>
/// An article as plain text. <see cref="Lead"/> is the opening prose without tables or infoboxes (what gets embedded);
/// the sections keep table rows as <c>a | b</c> lines.
/// </summary>
internal sealed record ArticleText(string Lead, IReadOnlyList<ArticleTextSection> Sections, GeoPoint? Coordinates);
