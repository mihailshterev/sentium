namespace Sentium.Orbis.Features.Kiwix;

internal sealed record KiwixSearchPage(int Total, IReadOnlyList<KiwixSearchItem> Items);
