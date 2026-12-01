using Sentium.Core.Constants;
using Sentium.Orbis.Common;
using Sentium.Orbis.Features.Downloads;
using Sentium.Orbis.Features.Indexing;
using Sentium.Orbis.Features.Maps;
using Sentium.Registry.Contracts;

namespace Sentium.Orbis.Features.Books;

/// <summary>
/// Reacts to the library settings: switching the library on resumes scanning, queued downloads and indexing (books and
/// maps) at once
/// instead of at their next poll; switching it off stops a running download (it resumes later from its partial file).
/// </summary>
internal sealed class LibrarySettingsChangedHandler(
    IServiceScopeFactory scopeFactory,
    LibraryScanSignal scanSignal,
    DownloadSignal downloadSignal,
    DownloadCancellations downloads,
    IntroIndexSignal indexSignal,
    MapPlaceIndexSignal mapSignal,
    LibraryEvents events) : ISettingsChangedHandler
{
    public async Task OnSettingsChangedAsync(string key, Guid? userId, CancellationToken ct = default)
    {
        if (!string.Equals(key, SettingsKeys.Library, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        if (await scope.ServiceProvider.GetRequiredService<LibraryGate>().IsOnAsync(ct))
        {
            scanSignal.Notify();
            downloadSignal.Notify();
            indexSignal.Notify();
            mapSignal.Notify();
        }
        else
        {
            downloads.StopAll();
        }

        events.Changed();
    }
}
