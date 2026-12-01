namespace Sentium.Orbis.Features.Search;

internal sealed record SemanticIntroHit(Guid BookId, string Path, string Title, string Snippet, float Score);
