using Sentium.Infrastructure.BackgroundWork;

namespace Sentium.Orbis.Features.Indexing;

/// <summary>
/// Wakes <see cref="IntroIndexWorker"/> when a scan activated a new book.
/// </summary>
internal sealed class IntroIndexSignal : WakeSignal;
