namespace Sentium.Orbis.Features.Books;

/// <summary>
/// One library scan at a time: the scan worker, a finished download and a failed integrity check all trigger one, and
/// two concurrent scans would both insert the same new file.
/// </summary>
internal sealed class LibraryScanLock : IDisposable
{
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task<IDisposable> AcquireAsync(CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        return new Release(gate);
    }

    public void Dispose() => gate.Dispose();

    private sealed class Release(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }
}
