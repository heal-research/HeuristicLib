using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>
/// Applies the child refiner to its own output, so one refinement is repeated as <c>refine(refine(refine(candidate)))</c>.
/// The candidates produced by the final iteration are returned.
/// </summary>
/// <remarks>
/// The child refiner is applied exactly <see cref="Iterations"/> times, and zero or less returns the candidates
/// unchanged. There is no early exit when an iteration
/// leaves a candidate unchanged, because candidate equality is not generally meaningful and a fixed iteration count
/// keeps the result reproducible. Each iteration receives its own forked random number generator, so the result does
/// not depend on how many random draws an individual iteration consumes.
/// </remarks>
[Configuration("IteratedRefiner")]
public sealed record IteratedRefiner<TCandidate>
    : WrappingOperator<Refinement, TCandidate>
{
    /// <summary>
    /// The number of times the child refiner is applied to each candidate. The expected value is positive.
    /// </summary>
    /// <remarks>Zero or less returns the candidates unchanged.</remarks>
    public int Iterations { get; init; }

    public static Parameter<IteratedRefiner<TCandidate>, int> IterationsParameter { get; } =
        new(nameof(Iterations), static refiner => refiner.Iterations, static (refiner, value) => refiner with { Iterations = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [IterationsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public IteratedRefiner(IOperator<Refinement, TCandidate> childOperator, int iterations)
        : base(childOperator)
    {
        Iterations = iterations;
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var childRefiner = scope.Resolve(ChildOperator);
        return new Executor(childRefiner, Iterations, scope.CancellationToken);
    }

    private sealed class Executor(IRefinementExecutor<TCandidate> childRefiner, int iterations, CancellationToken cancellationToken)
        : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var current = candidates;
            for (var i = 0; i < iterations; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                current = childRefiner.Refine(current, random.Fork(i));
            }

            return current;
        }
    }
}

public static class IteratedRefiner
{
    public static IteratedRefiner<TCandidate> Create<TCandidate>(IOperator<Refinement, TCandidate> childRefiner, int iterations) =>
        new(childRefiner, iterations);
}

public static class IteratedRefinerExtensions
{
    extension<TCandidate>(IOperator<Refinement, TCandidate> refiner)
    {
        public IteratedRefiner<TCandidate> AsIterated(int iterations) =>
            new IteratedRefiner<TCandidate>(refiner, iterations);
    }
}
