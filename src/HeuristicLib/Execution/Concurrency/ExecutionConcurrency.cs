namespace HEAL.HeuristicLib.Execution;

/// <summary>
/// Selects whether batch items run sequentially or concurrently, and how many may run at once.
/// </summary>
/// <remarks>
/// The setting does not change results, only scheduling and how failures surface: a sequential batch throws the
/// failing item's original exception, and a concurrent batch throws an <see cref="AggregateException"/> as the Task
/// Parallel Library does. <see cref="BatchExecution"/> states the details.
/// </remarks>
public sealed record ExecutionConcurrency
{
    public ExecutionConcurrencyKind Kind { get; }

    public int MaximumConcurrency { get; }

    private ExecutionConcurrency(ExecutionConcurrencyKind kind, int maximumConcurrency)
    {
        Kind = kind;
        MaximumConcurrency = maximumConcurrency;
    }

    public static ExecutionConcurrency Sequential() => new(ExecutionConcurrencyKind.Sequential, 1);

    public static ExecutionConcurrency Concurrent() => new(ExecutionConcurrencyKind.Concurrent, int.MaxValue);

    public static ExecutionConcurrency Concurrent(int maximumConcurrency)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumConcurrency);

        return new ExecutionConcurrency(ExecutionConcurrencyKind.Concurrent, maximumConcurrency);
    }
}

public enum ExecutionConcurrencyKind
{
    Sequential,
    Concurrent
}
