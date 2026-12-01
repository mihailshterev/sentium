using Sentium.Infrastructure.BackgroundWork;

namespace Sentium.Orbis.Features.Downloads;

/// <summary>
/// Wakes <see cref="DownloadWorker"/> when a download was queued or resumed.
/// </summary>
internal sealed class DownloadSignal : WakeSignal;
