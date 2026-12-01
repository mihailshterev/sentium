using Sentium.Infrastructure.BackgroundWork;

namespace Sentium.Orbis.Features.Maps;

/// <summary>
/// Wakes <see cref="MapPlaceIndexWorker"/> when the library is switched back on.
/// </summary>
internal sealed class MapPlaceIndexSignal : WakeSignal;
