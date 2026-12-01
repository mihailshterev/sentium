using Microsoft.Extensions.Options;

namespace Sentium.Infrastructure.Inference;

/// <summary>
/// Admits at most <see cref="InferenceOptions.ChatSlots"/> chat-model requests at a time - the inference server's
/// parallel slots - and hands a freed slot to a waiting interactive request before any background one. Without it every
/// caller queues first-come-first-served inside the server, so a summary or an evaluation queued a moment earlier
/// delays the reply someone is waiting for and evicts that conversation's cached prompt.
/// </summary>
internal sealed class InferenceGate(IOptions<InferenceOptions> options)
{
    private readonly Lock _gate = new();
    private readonly Queue<TaskCompletionSource> _interactive = new();
    private readonly Queue<TaskCompletionSource> _background = new();
    private int _available = options.Value.ChatSlots;

    /// <summary>
    /// Waits for a slot. A background request also waits while any interactive one does. Dispose the permit to free
    /// the slot.
    /// </summary>
    public async ValueTask<IDisposable> AcquireAsync(bool background, CancellationToken ct)
    {
        TaskCompletionSource waiter;
        lock (_gate)
        {
            if (_available > 0 && (!background || _interactive.Count == 0))
            {
                _available--;
                return new Permit(this);
            }

            waiter = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            (background ? _background : _interactive).Enqueue(waiter);
        }

        await using (ct.Register(static state => ((TaskCompletionSource)state!).TrySetCanceled(), waiter))
        {
            // Release hands the slot over by completing the waiter; a cancelled waiter is skipped there.
            await waiter.Task;
        }

        return new Permit(this);
    }

    private void Release()
    {
        lock (_gate)
        {
            while (_interactive.TryDequeue(out var next) || _background.TryDequeue(out next))
            {
                if (next.TrySetResult())
                {
                    return;
                }
            }

            _available++;
        }
    }

    /// <summary>
    /// One slot; disposing it more than once frees it once.
    /// </summary>
    private sealed class Permit(InferenceGate gate) : IDisposable
    {
        private int _released;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _released, 1) == 0)
            {
                gate.Release();
            }
        }
    }
}
