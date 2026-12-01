namespace Sentium.Orbis.Features.Catalog;

internal sealed record CatalogFacetsDto(IReadOnlyList<CatalogFacet> Languages, IReadOnlyList<CatalogFacet> Categories);
