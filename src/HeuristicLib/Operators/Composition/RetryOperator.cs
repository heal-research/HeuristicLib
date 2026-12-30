using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Signals that an operation attempt failed and may be repeated by a configured retry wrapper.</summary>
public sealed class RetryableOperationException : Exception
{
    public RetryableOperationException(string message) : base(message) { }
    public RetryableOperationException(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Repeats a child operation when it throws <see cref="RetryableOperationException"/>, up to
/// <see cref="MaximumAttempts"/> times.
/// </summary>
/// <remarks>MaximumAttempts includes the first call. Attempts reuse the same arguments and child without rollback, and each attempt
/// receives its own fork of the RNG, so a retry does not repeat the draws of the attempt that failed.
/// Successful calls return immediately. Other failures, including cancellation and aggregate exceptions, propagate without retry.</remarks>
[Configuration("RetryOperator")]
public sealed record RetryOperator<TOperation, TCandidate> : WrappingOperator<TOperation, TCandidate>
    where TOperation : IOperation<TOperation>
{
    public RetryOperator(IOperator<TOperation, TCandidate> childOperator, int maximumAttempts) : base(childOperator)
    {
        MaximumAttempts = maximumAttempts;
    }

    /// <summary>The most attempts for one call, including the first. The expected value is positive.</summary>
    /// <remarks>Validation rejects zero or less, which leaves no call to return a result.</remarks>
    public int MaximumAttempts { get; init; }

    public static Parameter<RetryOperator<TOperation, TCandidate>, int> MaximumAttemptsParameter { get; } =
        new(nameof(MaximumAttempts), static retry => retry.MaximumAttempts, static (retry, value) => retry with { MaximumAttempts = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [MaximumAttemptsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(MaximumAttempts > 0, MaximumAttemptsParameter, "must be positive");
    }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        var childOperator = scope.ResolveOperator(ChildOperator);
        return TOperation.Wrap<TCandidate, TSearchState, RetryWrapper>(childOperator, new RetryWrapper(MaximumAttempts));
    }
}

file readonly struct RetryWrapper(int maximumAttempts) : IInvocationWrapper
{
    public TResult Invoke<TInvocation, TResult>(TInvocation invocation) where TInvocation : struct, IInvocation<TResult>
    {
        var attempt = 1;
        while (true)
        {
            try
            {
                return invocation.Proceed(random: invocation.Random.Fork(attempt));
            }
            catch (RetryableOperationException) when (attempt < maximumAttempts)
            {
                // Retry with the same arguments and the random stream of the next attempt.
                attempt++;
            }
        }
    }
}

public static class RetryOperator
{
    public static RetryOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, int maximumAttempts)
        where TOperation : IOperation<TOperation> => new(childOperator, maximumAttempts);
}

public static class RetryOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : IOperation<TOperation>
    {
        public RetryOperator<TOperation, TCandidate> Retry(int maximumAttempts) => new(source, maximumAttempts);
    }
}
