using System.Net;

namespace Sentium.Infrastructure.Inference;

/// <summary>
/// A response body that frees its <see cref="InferenceGate"/> slot once it has been read to the end or disposed.
/// </summary>
internal sealed class GatedContent : HttpContent
{
    private readonly HttpContent _inner;
    private readonly IDisposable _permit;

    public GatedContent(HttpContent inner, IDisposable permit)
    {
        _inner = inner;
        _permit = permit;

        foreach (var header in inner.Headers)
        {
            Headers.TryAddWithoutValidation(header.Key, header.Value);
        }
    }

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        await _inner.CopyToAsync(stream);
        _permit.Dispose();
    }

    protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken cancellationToken)
    {
        await _inner.CopyToAsync(stream, cancellationToken);
        _permit.Dispose();
    }

    protected override async Task<Stream> CreateContentReadStreamAsync()
    {
        return new GatedStream(await _inner.ReadAsStreamAsync(), _permit);
    }

    protected override async Task<Stream> CreateContentReadStreamAsync(CancellationToken cancellationToken)
    {
        return new GatedStream(await _inner.ReadAsStreamAsync(cancellationToken), _permit);
    }

    protected override Stream CreateContentReadStream(CancellationToken cancellationToken)
    {
        return new GatedStream(_inner.ReadAsStream(cancellationToken), _permit);
    }

    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _inner.Dispose();
            _permit.Dispose();
        }

        base.Dispose(disposing);
    }
}
