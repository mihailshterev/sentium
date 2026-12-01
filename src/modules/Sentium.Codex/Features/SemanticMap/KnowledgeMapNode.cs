namespace Sentium.Codex.Features.SemanticMap;

/// <summary>
/// A chunk as a graph node: a preview only; the full text is fetched for the one node that is opened.
/// </summary>
internal sealed record KnowledgeMapNode
{
    public required string Id { get; init; }
    public required string Content { get; init; }
    public required string Source { get; init; }
    public required string SourceType { get; init; }
    public required string Collection { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public IReadOnlyDictionary<string, string> Metadata { get; init; } = new Dictionary<string, string>();
}
