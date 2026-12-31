using System.Runtime.ExceptionServices;

namespace HEAL.HeuristicLib.Execution;

/// <summary>
/// Runs one asynchronous call per batch item, such as a request to a simulation service, and blocks the calling thread
/// until every started call has ended.
/// </summary>
/// <remarks>
/// It is the counterpart of <see cref="BatchExecution"/> for calls that wait instead of computing. As there, every item
/// receives a random number generator forked from its batch position and its result stands at that position, so the
/// results do not depend on the limit or on the order in which the calls end.
/// <para>
/// The limit is a <see cref="SemaphoreSlim"/>. Batches that share it share the limit, whichever run or problem they
/// belong to, and take turns when they wait for it.
/// </para>
/// <para>
/// The first failure cancels the calls in flight, and no further call starts. The batch then throws the original
/// exception, whatever the limit, and drops what other calls throw afterwards. <see cref="BatchExecution"/> instead lets
/// running items finish and throws an <see cref="AggregateException"/> from a concurrent batch. A call that throws an
/// <see cref="OperationCanceledException"/> although the batch was not canceled, such as for a time limit of its own, has
/// failed too.
/// </para>
/// <para>
/// Empty batches return an empty result even when canceled. If a cancellation leaves an item of the batch without a result,
/// the batch throws an <see cref="OperationCanceledException"/> with that token once the started calls have ended. If all
/// calls were started and still return their results, the batch returns them. Whatever the calls throw after the
/// cancellation belongs to it, because an aborted connection often surfaces as another error.
/// </para>
/// <para>
/// Calls start one after another in batch order. Work that a call does before its first <c>await</c> holds up the start of
/// the others, so put expensive work there into <see cref="Task.Run(Action)"/>. The calls run on the thread pool, not on the
/// synchronization context of the caller.
/// </para>
/// <para>
/// Each batch blocks one thread. When far more batches than processors wait at once, the thread pool runs short of threads
/// for the answers, which delays them and any cancellation by a timer. Raise its minimum with
/// <see cref="ThreadPool.SetMinThreads"/> by one thread for each batch that waits at the same time.
/// </para>
/// </remarks>
public static class ConcurrentTasks
{
    /// <summary>Runs one call per item and returns their results in batch order.</summary>
    /// <param name="list">The batch.</param>
    /// <param name="func">
    /// Starts the work of one item. Its token is canceled with the batch and by the first failure. A call that ignores the
    /// token holds up the end of the batch.
    /// </param>
    /// <param name="random">The source from which every item gets its own generator.</param>
    /// <param name="slots">
    /// Every call holds one slot from its start to its end. A call that starts another batch with the same slots needs a
    /// further one and waits until it is canceled if none is left. Do not dispose the semaphore while a batch uses it.
    /// </param>
    /// <param name="cancellationToken">Cancels the batch.</param>
    /// <exception cref="OperationCanceledException">A cancellation left an item without a result.</exception>
    public static IReadOnlyList<TOut> Execute<TIn, TOut>(
        IReadOnlyList<TIn> list, Func<TIn, IRandomNumberGenerator, CancellationToken, Task<TOut>> func, IRandomNumberGenerator random,
        SemaphoreSlim slots, CancellationToken cancellationToken = default)
    {
        if (list.Count == 0)
            return [];
        cancellationToken.ThrowIfCancellationRequested();

        // The pool drives the calls. Their continuations would otherwise wait for the synchronization context of the thread
        // that this method blocks, such as a user interface thread.
        return Task.Run(() => RunAsync(list, func, random, slots, cancellationToken), CancellationToken.None).GetAwaiter().GetResult();
    }

    private static async Task<TOut[]> RunAsync<TIn, TOut>(
        IReadOnlyList<TIn> list, Func<TIn, IRandomNumberGenerator, CancellationToken, Task<TOut>> func, IRandomNumberGenerator random,
        SemaphoreSlim slots, CancellationToken cancellationToken)
    {
        var results = new TOut[list.Count];
        var finished = 0;
        ExceptionDispatchInfo? failure = null;
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var calls = new List<Task>(list.Count);
        try
        {
            // Asks for one slot at a time. Batches that share the semaphore then take turns, whatever their sizes.
            for (var index = 0; index < list.Count; index++)
            {
                await slots.WaitAsync(stop.Token).ConfigureAwait(false);
                // A slot can come free in the moment of the stop, and the linked token may learn of a cancellation later.
                if (stop.IsCancellationRequested || cancellationToken.IsCancellationRequested)
                {
                    slots.Release();
                    break;
                }

                calls.Add(RunItem(index));
            }
        }
        catch (Exception exception)
        {
            Stop(exception);
        }

        // Awaits every call to its end, so that none outlives the batch. RunItem never throws.
        await Task.WhenAll(calls).ConfigureAwait(false);

        failure?.Throw();
        // A cancellation that came after the last result does not discard the complete batch.
        if (finished < list.Count)
            cancellationToken.ThrowIfCancellationRequested();
        return results;

        async Task RunItem(int index)
        {
            try
            {
                results[index] = await func(list[index], random.Fork(index), stop.Token).ConfigureAwait(false);
                Interlocked.Increment(ref finished);
            }
            catch (Exception exception)
            {
                Stop(exception);
            }
            finally
            {
                slots.Release();
            }
        }

        void Stop(Exception exception)
        {
            if (cancellationToken.IsCancellationRequested
                || Interlocked.CompareExchange(ref failure, ExceptionDispatchInfo.Capture(exception), null) is not null)
            {
                return;
            }

            try
            {
                stop.Cancel();
            }
            catch (AggregateException)
            {
                // A callback that a call registered for its cancellation has failed. The failure above is the cause to report.
            }
        }
    }
}
