namespace Sentium.Orbis.Features.Html;

/// <summary>
/// The lead has an empty <see cref="Heading"/> and level 1. <see cref="Anchor"/> is the heading's id, usable as a URL
/// fragment.
/// </summary>
internal sealed record ArticleTextSection(string Heading, int Level, string? Anchor, string Text);
