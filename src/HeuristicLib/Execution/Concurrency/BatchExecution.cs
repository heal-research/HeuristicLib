using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Execution;

/// <summary>
/// Runs one call per batch item, sequentially or concurrently, with a random number generator forked from the item's
/// batch position, so the results do not depend on the maximum degree of parallelism.
/// </summary>
/// <remarks>
/// The maximum degree of parallelism means what it means for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>:
/// -1 lets <see cref="System.Threading.Tasks.Parallel"/> decide, a positive value caps the items processed at once, and
/// other values throw an <see cref="ArgumentOutOfRangeException"/>. With 1 the batch runs sequentially, in order on the
/// calling thread.
/// <para>
/// Failures follow the Task Parallel Library. A sequential batch stops at the first failing item and throws its
/// original exception. A concurrent batch throws an <see cref="AggregateException"/> whose inner exceptions are the
/// item failures observed before the remaining items were cancelled, as <see cref="System.Threading.Tasks.Parallel"/>
/// does. Once an item fails, no further item starts, but items already running finish.
/// </para>
/// <para>
/// The <c>Execute</c> methods check their cancellation token before each item. A canceled batch throws an
/// <see cref="OperationCanceledException"/> and returns no partial result, also when it runs concurrently.
/// </para>
/// </remarks>
public static class BatchExecution
{
    public static IReadOnlyList<TOut> Execute<TOut>(int count, Func<IRandomNumberGenerator, TOut> func, IRandomNumberGenerator random, int maxDegreeOfParallelism, CancellationToken cancellationToken = default) =>
        Run<CountBatch<TOut>, TOut>(count, new(func), random, maxDegreeOfParallelism, cancellationToken);

    public static IReadOnlyList<TOut> Execute<TIn, TOut>(IReadOnlyList<TIn> list, Func<TIn, IRandomNumberGenerator, TOut> func, IRandomNumberGenerator random, int maxDegreeOfParallelism, CancellationToken cancellationToken = default) =>
        Run<ListBatch<TIn, TOut>, TOut>(list.Count, new(list, func), random, maxDegreeOfParallelism, cancellationToken);

    public static IReadOnlyList<TOut> Execute<TIn, TState, TOut>(IReadOnlyList<TIn> list, TState state, Func<TIn, IRandomNumberGenerator, TState, TOut> func, IRandomNumberGenerator random, int maxDegreeOfParallelism, CancellationToken cancellationToken = default) =>
        Run<StatefulListBatch<TIn, TState, TOut>, TOut>(list.Count, new(list, state, func), random, maxDegreeOfParallelism, cancellationToken);

    public static IReadOnlyList<TOut> Execute<TState, TOut>(int count, TState state, Func<IRandomNumberGenerator, TState, TOut> func, IRandomNumberGenerator random, int maxDegreeOfParallelism, CancellationToken cancellationToken = default) =>
        Run<StatefulCountBatch<TState, TOut>, TOut>(count, new(state, func), random, maxDegreeOfParallelism, cancellationToken);

    public static IReadOnlyList<TOut> Sequential<TOut>(int count, Func<IRandomNumberGenerator, TOut> func, IRandomNumberGenerator random) =>
        Execute(count, func, random, 1);

    public static IReadOnlyList<TOut> Sequential<TIn, TOut>(IReadOnlyList<TIn> list, Func<TIn, IRandomNumberGenerator, TOut> func, IRandomNumberGenerator random) =>
        Execute(list, func, random, 1);

    public static IReadOnlyList<TOut> Sequential<TIn, TState, TOut>(IReadOnlyList<TIn> list, TState state, Func<TIn, IRandomNumberGenerator, TState, TOut> func, IRandomNumberGenerator random) =>
        Execute(list, state, func, random, 1);

    public static IReadOnlyList<TOut> Sequential<TState, TOut>(int count, TState state, Func<IRandomNumberGenerator, TState, TOut> func, IRandomNumberGenerator random) =>
        Execute(count, state, func, random, 1);

    public static IReadOnlyList<TOut> Parallel<TOut>(int count, Func<IRandomNumberGenerator, TOut> func, IRandomNumberGenerator random) =>
        Execute(count, func, random, -1);

    public static IReadOnlyList<TOut> Parallel<TOut>(int count, Func<IRandomNumberGenerator, TOut> func, IRandomNumberGenerator random, int maxDegreeOfParallelism) =>
        Execute(count, func, random, maxDegreeOfParallelism);

    public static IReadOnlyList<TOut> Parallel<TIn, TOut>(IReadOnlyList<TIn> list, Func<TIn, IRandomNumberGenerator, TOut> func, IRandomNumberGenerator random) =>
        Execute(list, func, random, -1);

    public static IReadOnlyList<TOut> Parallel<TIn, TOut>(IReadOnlyList<TIn> list, Func<TIn, IRandomNumberGenerator, TOut> func, IRandomNumberGenerator random, int maxDegreeOfParallelism) =>
        Execute(list, func, random, maxDegreeOfParallelism);

    public static IReadOnlyList<TOut> Parallel<TIn, TState, TOut>(IReadOnlyList<TIn> list, TState state, Func<TIn, IRandomNumberGenerator, TState, TOut> func, IRandomNumberGenerator random) =>
        Execute(list, state, func, random, -1);

    public static IReadOnlyList<TOut> Parallel<TIn, TState, TOut>(IReadOnlyList<TIn> list, TState state, Func<TIn, IRandomNumberGenerator, TState, TOut> func, IRandomNumberGenerator random, int maxDegreeOfParallelism) =>
        Execute(list, state, func, random, maxDegreeOfParallelism);

    public static IReadOnlyList<TOut> Parallel<TState, TOut>(int count, TState state, Func<IRandomNumberGenerator, TState, TOut> func, IRandomNumberGenerator random) =>
        Execute(count, state, func, random, -1);

    public static IReadOnlyList<TOut> Parallel<TState, TOut>(int count, TState state, Func<IRandomNumberGenerator, TState, TOut> func, IRandomNumberGenerator random, int maxDegreeOfParallelism) =>
        Execute(count, state, func, random, maxDegreeOfParallelism);

    // As ParallelOptions.MaxDegreeOfParallelism accepts it: -1 or a positive value.
    internal static bool IsValidMaxDegreeOfParallelism(int maxDegreeOfParallelism) => maxDegreeOfParallelism is -1 or > 0;

    internal static void ThrowIfInvalidMaxDegreeOfParallelism(int maxDegreeOfParallelism, [CallerArgumentExpression(nameof(maxDegreeOfParallelism))] string? parameterName = null)
    {
        if (!IsValidMaxDegreeOfParallelism(maxDegreeOfParallelism))
            throw new ArgumentOutOfRangeException(parameterName, maxDegreeOfParallelism, "The maximum degree of parallelism must be positive or -1.");
    }

    private static IReadOnlyList<TOut> Run<TBatch, TOut>(int count, TBatch batch, IRandomNumberGenerator random, int maxDegreeOfParallelism, CancellationToken cancellationToken)
        where TBatch : struct, IBatch<TOut>
    {
        ThrowIfInvalidMaxDegreeOfParallelism(maxDegreeOfParallelism);

        return maxDegreeOfParallelism == 1
            ? RunSequentially<TBatch, TOut>(count, batch, random, cancellationToken)
            : RunConcurrently<TBatch, TOut>(count, batch, random, maxDegreeOfParallelism, cancellationToken);
    }

    private static TOut[] RunSequentially<TBatch, TOut>(int count, TBatch batch, IRandomNumberGenerator random, CancellationToken cancellationToken)
        where TBatch : struct, IBatch<TOut>
    {
        var result = new TOut[count];
        Fill(batch, random, result, 0, count, loopState: null, cancellationToken);
        return result;
    }

    // Separate from RunSequentially so that the sequential path does not allocate the lambda's closure.
    private static TOut[] RunConcurrently<TBatch, TOut>(int count, TBatch batch, IRandomNumberGenerator random, int maxDegreeOfParallelism, CancellationToken cancellationToken)
        where TBatch : struct, IBatch<TOut>
    {
        if (count == 0)
            return [];

        var partitions = Partitioner.Create(0, count);
        var options = new ParallelOptions { MaxDegreeOfParallelism = maxDegreeOfParallelism, CancellationToken = cancellationToken };
        var result = new TOut[count];
        try
        {
            System.Threading.Tasks.Parallel.ForEach(partitions, options, (range, loopState) => Fill(batch, random, result, range.Item1, range.Item2, loopState, cancellationToken));
        }
        catch (AggregateException exception) when (cancellationToken.IsCancellationRequested && exception.InnerExceptions.All(static inner => inner is OperationCanceledException))
        {
            // Parallel itself unwraps only cancellations that carry exactly this token, not those of a linked token.
            throw new OperationCanceledException(exception.Message, exception, cancellationToken);
        }

        return result;
    }

    // A concurrent batch passes its loop state, so that no further item starts once another item has failed.
    private static void Fill<TBatch, TOut>(TBatch batch, IRandomNumberGenerator random, TOut[] result, int start, int end, ParallelLoopState? loopState, CancellationToken cancellationToken)
        where TBatch : struct, IBatch<TOut>
    {
        for (int i = start; i < end; i++)
        {
            if (loopState is not null && loopState.ShouldExitCurrentIteration)
                return;

            cancellationToken.ThrowIfCancellationRequested();
            result[i] = batch.Produce(i, random.Fork(i));
        }
    }

    // Produces item index of one batch. Each input shape implements it as a struct, so the batch is never boxed. For a
    // value-type output the generic bodies are specialized per shape and call Produce directly. For a reference-type output
    // the runtime shares their code and reaches Produce through a generic lookup.
    private interface IBatch<TOut>
    {
        TOut Produce(int index, IRandomNumberGenerator random);
    }

    private readonly struct CountBatch<TOut>(Func<IRandomNumberGenerator, TOut> func) : IBatch<TOut>
    {
        public TOut Produce(int index, IRandomNumberGenerator random) => func(random);
    }

    private readonly struct StatefulCountBatch<TState, TOut>(TState state, Func<IRandomNumberGenerator, TState, TOut> func) : IBatch<TOut>
    {
        public TOut Produce(int index, IRandomNumberGenerator random) => func(random, state);
    }

    private readonly struct ListBatch<TIn, TOut>(IReadOnlyList<TIn> list, Func<TIn, IRandomNumberGenerator, TOut> func) : IBatch<TOut>
    {
        public TOut Produce(int index, IRandomNumberGenerator random) => func(list[index], random);
    }

    private readonly struct StatefulListBatch<TIn, TState, TOut>(IReadOnlyList<TIn> list, TState state, Func<TIn, IRandomNumberGenerator, TState, TOut> func) : IBatch<TOut>
    {
        public TOut Produce(int index, IRandomNumberGenerator random) => func(list[index], random, state);
    }
}
