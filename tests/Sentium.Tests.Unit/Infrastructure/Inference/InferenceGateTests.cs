using System.Net;
using Microsoft.Extensions.Options;
using Sentium.Infrastructure.Inference;
using Xunit;

namespace Sentium.Tests.Unit.Infrastructure.Inference;

public sealed class InferenceGateTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task FreedSlot_GoesToAWaitingInteractiveRequest_BeforeAnEarlierBackgroundOne()
    {
        var ct = TestContext.Current.CancellationToken;
        var gate = NewGate(slots: 1);
        var held = await gate.AcquireAsync(background: false, ct);

        var background = gate.AcquireAsync(background: true, ct).AsTask();
        var interactive = gate.AcquireAsync(background: false, ct).AsTask();
        held.Dispose();

        var first = await interactive.WaitAsync(WaitLimit, ct);
        Assert.False(background.IsCompleted);

        first.Dispose();
        (await background.WaitAsync(WaitLimit, ct)).Dispose();
    }

    [Fact]
    public async Task CancelledWaiter_DoesNotSwallowTheSlot()
    {
        var ct = TestContext.Current.CancellationToken;
        var gate = NewGate(slots: 1);
        var held = await gate.AcquireAsync(background: false, ct);

        using var cancel = new CancellationTokenSource();
        var abandoned = gate.AcquireAsync(background: false, cancel.Token).AsTask();
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned);

        held.Dispose();
        (await gate.AcquireAsync(background: true, ct).AsTask().WaitAsync(WaitLimit, ct)).Dispose();
    }

    [Fact]
    public async Task DisposingAPermitTwice_FreesOneSlot()
    {
        var ct = TestContext.Current.CancellationToken;
        var gate = NewGate(slots: 1);
        var permit = await gate.AcquireAsync(background: false, ct);
        permit.Dispose();
        permit.Dispose();

        var first = await gate.AcquireAsync(background: false, ct);
        var second = gate.AcquireAsync(background: false, ct).AsTask();

        Assert.False(second.IsCompleted);
        first.Dispose();
        (await second.WaitAsync(WaitLimit, ct)).Dispose();
    }

    [Fact]
    public async Task Handler_HoldsTheSlotUntilTheBodyIsRead()
    {
        var ct = TestContext.Current.CancellationToken;
        var gate = NewGate(slots: 1);
        using var handler = NewHandler(gate);
        using var client = new HttpClient(handler, disposeHandler: false);

        // Streamed, as the chat client reads answers: the body is still unread when the headers arrive.
        using var request = new HttpRequestMessage(HttpMethod.Post, "http://llm/v1/chat/completions") { Content = new StringContent("{}") };
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        var waiting = gate.AcquireAsync(background: false, ct).AsTask();
        Assert.False(waiting.IsCompleted);

        await response.Content.ReadAsStringAsync(ct);
        (await waiting.WaitAsync(WaitLimit, ct)).Dispose();
    }

    [Fact]
    public async Task Handler_LetsModelListingsThrough_WithoutASlot()
    {
        var ct = TestContext.Current.CancellationToken;
        var gate = NewGate(slots: 1);
        var held = await gate.AcquireAsync(background: false, ct);
        using var handler = NewHandler(gate);
        using var client = new HttpClient(handler, disposeHandler: false);

        using var response = await client.GetAsync("http://llm/models", ct).WaitAsync(WaitLimit, ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        held.Dispose();
    }

    [Fact]
    public async Task BackgroundScope_MarksOnlyTheCallsInsideIt()
    {
        Assert.False(InferencePriority.IsBackground);

        using (InferencePriority.Background())
        {
            await Task.Yield();
            Assert.True(InferencePriority.IsBackground);
        }

        Assert.False(InferencePriority.IsBackground);
    }

    private static InferenceGate NewGate(int slots) => new(Options.Create(new InferenceOptions { ChatSlots = slots }));

    private static InferenceGateHandler NewHandler(InferenceGate gate) =>
        new(gate, Options.Create(new InferenceOptions())) { InnerHandler = new StubHandler() };

    private sealed class StubHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"ok\":true}") });
        }
    }
}
