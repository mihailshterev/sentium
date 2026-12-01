namespace Sentium.Infrastructure.Inference;

/// <summary>
/// A read-only response stream that frees its <see cref="InferenceGate"/> slot at the end of the body or on dispose.
/// </summary>
internal sealed class GatedStream(Stream inner, IDisposable permit) : Stream
{
    public override bool CanRead => inner.CanRead;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Ended(inner.Read(buffer, offset, count));

    public override int Read(Span<byte> buffer) => Ended(inner.Read(buffer));

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        return Ended(await inner.ReadAsync(buffer.AsMemory(offset, count), cancellationToken));
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        return Ended(await inner.ReadAsync(buffer, cancellationToken));
    }

    public override void Flush()
    {
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override async ValueTask DisposeAsync()
    {
        await inner.DisposeAsync();
        permit.Dispose();
        await base.DisposeAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            inner.Dispose();
            permit.Dispose();
        }

        base.Dispose(disposing);
    }

    private int Ended(int read)
    {
        if (read == 0)
        {
            permit.Dispose();
        }

        return read;
    }
}
