using System.Collections;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Applies the child to its own output <see cref="Iterations"/> times.</summary>
/// <remarks>Each iteration draws from its own random stream. There is no early exit when an iteration changes nothing.</remarks>
[Configuration("IteratedOperator")]
public sealed record IteratedOperator<TOperation, TCandidate> : WrappingOperator<TOperation, TCandidate>, ISequentialOperator
    where TOperation : IChainableOperation<TOperation>
{
    public IteratedOperator(IOperator<TOperation, TCandidate> childOperator, int iterations) : base(childOperator)
    {
        Iterations = iterations;
    }

    /// <summary>How often the child is applied. The expected value is positive. Zero or less returns the input unchanged.</summary>
    public int Iterations { get; init; }

    public IReadOnlyList<IOperator> Stages => Iterations > 1 ? [ChildOperator, ChildOperator] : [ChildOperator];

    public override bool Restores(ICandidateInvariant<TCandidate> invariant) => Iterations > 0 && base.Restores(invariant);

    public static Parameter<IteratedOperator<TOperation, TCandidate>, int> IterationsParameter { get; } =
        new(nameof(Iterations), static owner => owner.Iterations, static (owner, value) => owner with { Iterations = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [IterationsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        TOperation.Chain<TCandidate, TSearchState>(new Repetition(scope.ResolveOperator(ChildOperator), Math.Max(Iterations, 0)), scope.CancellationToken);

    // Needs the same memory for any number of iterations.
    private sealed class Repetition(IExecutor step, int count) : IReadOnlyList<IExecutor>
    {
        public int Count => count;

        public IExecutor this[int index] => index >= 0 && index < count ? step : throw new ArgumentOutOfRangeException(nameof(index));

        public IEnumerator<IExecutor> GetEnumerator() => Enumerable.Repeat(step, count).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

public static class IteratedOperator
{
    public static IteratedOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, int iterations)
        where TOperation : IChainableOperation<TOperation> => new(childOperator, iterations);
}

public static class IteratedOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : IChainableOperation<TOperation>
    {
        public IteratedOperator<TOperation, TCandidate> AsIterated(int iterations) => new(source, iterations);
    }
}
