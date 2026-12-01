using Sentium.Core.Results;

namespace Sentium.Orbis.Features.Catalog;

internal sealed record CatalogQuery : PaginationQuery
{
    public string? Q { get; init; }

    public string? Language { get; init; }

    public string? Category { get; init; }
}
