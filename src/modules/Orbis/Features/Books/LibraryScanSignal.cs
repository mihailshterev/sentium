using Sentium.Infrastructure.BackgroundWork;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// Asks <see cref="LibraryScanWorker"/> for a scan now (a Sovereign pressed "rescan", or a download finished).
/// </summary>
internal sealed class LibraryScanSignal : WakeSignal;
