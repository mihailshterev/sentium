using Microsoft.Extensions.Options;

namespace Sentium.Infrastructure.Inference;

/// <summary>
/// Puts every chat completion through <see cref="InferenceGate"/>. The slot is held until the response body has been
/// read to the end or disposed - a streamed answer occupies the server until its last token - and freed after
/// <see cref="InferenceOptions.Timeout"/> at the latest, so a response nobody disposes can never hold it for good.
/// Model listings, health and metrics requests pass straight through.
/// </summary>
internal sealed class InferenceGateHandler(InferenceGate gate, IOptions<InferenceOptions> options) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!IsCompletion(request))
        {
            return await base.SendAsync(request, cancellationToken);
        }

        var slot = await gate.AcquireAsync(InferencePriority.IsBackground, cancellationToken);
        var permit = new ExpiringPermit(slot, options.Value.Timeout);
        try
        {
            var response = await base.SendAsync(request, cancellationToken);
            response.Content = new GatedContent(response.Content, permit);
            return response;
        }
        catch
        {
            permit.Dispose();
            throw;
        }
    }

    private static bool IsCompletion(HttpRequestMessage request)
    {
        return request.Method == HttpMethod.Post
            && request.RequestUri?.AbsolutePath.EndsWith("/completions", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>
    /// Frees the slot when disposed, or when its lifetime runs out first.
    /// </summary>
    private sealed class ExpiringPermit : IDisposable
    {
        private readonly IDisposable _slot;
        private readonly Timer _expiry;

        public ExpiringPermit(IDisposable slot, TimeSpan lifetime)
        {
            _slot = slot;
            _expiry = new Timer(static state => ((IDisposable)state!).Dispose(), slot, lifetime, Timeout.InfiniteTimeSpan);
        }

        public void Dispose()
        {
            _expiry.Dispose();
            _slot.Dispose();
        }
    }
}
