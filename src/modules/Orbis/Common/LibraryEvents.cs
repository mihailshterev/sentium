using Sentium.Infrastructure.Realtime;

namespace Sentium.Orbis.Common;

/// <summary>
/// Tells every open portal the library changed (books, catalog, downloads); the pages refetch.
/// </summary>
internal sealed class LibraryEvents(IRealtimePublisher realtime)
{
    public void Changed() => realtime.Publish(new RealtimeEvent(RealtimeTopics.Library, RealtimeAudience.Everyone));
}
