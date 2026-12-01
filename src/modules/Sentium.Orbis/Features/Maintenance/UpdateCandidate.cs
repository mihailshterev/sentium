using Sentium.Orbis.Entities;

namespace Sentium.Orbis.Features.Maintenance;

internal sealed record UpdateCandidate(Book Book, CatalogEntry Entry);
