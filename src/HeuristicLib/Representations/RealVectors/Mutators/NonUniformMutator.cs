using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.RealVectors;

/// <summary>
/// Moves selected coordinates toward a randomly chosen bound with a strength that decays over
/// <see cref="MaximumIterations"/>. Each successful nonempty batch advances the executor's iteration once, also when
/// batches run concurrently.
/// </summary>
/// <remarks>
/// Static calls take explicit progress.
/// <para/>
/// Described as non-uniform mutation by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer. The step <c>y * (1 - r^((1 - t/T)^b))</c> is defined up to <c>t = T</c>, where it is zero. Later iterations
/// keep that end of the schedule and return the candidate.
/// </remarks>
[Configuration("RealVector.NonUniformMutator")]
public record NonUniformMutator : Mutator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public NonUniformMutator(int maximumIterations)
    {
        MaximumIterations = maximumIterations;
    }

    /// <summary>The number of iterations over which the step size decays. The expected value is positive.</summary>
    /// <remarks>Zero or less means the schedule is complete, so candidates return unchanged without drawing.</remarks>
    public int MaximumIterations { get; init; }

    /// <summary>The exponent with which the remaining progress shrinks the step size. The expected value is positive.</summary>
    /// <remarks>
    /// Zero makes the step size independent of the iteration, and <c>NaN</c> acts as zero. A negative value enlarges
    /// later steps, and positive infinity allows a step only in the first iteration.
    /// </remarks>
    public double IterationDependency { get; init; } = 5;
    /// <summary>
    /// The positions to change. An integer is an exact count, which is expected to be nonnegative. A fraction is a
    /// per-position probability, expected in <c>[0, 1]</c>, and <c>1.0</c> means all positions.
    /// </summary>
    /// <remarks>
    /// A negative count and a probability at most zero or <c>NaN</c> change nothing. A count above the vector length and
    /// a probability above one change every position.
    /// </remarks>
    public CountOrFraction Positions { get; init; } = 1;

    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<NonUniformMutator, int> MaximumIterationsParameter { get; } =
        new(nameof(MaximumIterations), static configuration => configuration.MaximumIterations, static (configuration, value) => configuration with { MaximumIterations = value });

    public static Parameter<NonUniformMutator, double> IterationDependencyParameter { get; } =
        new(nameof(IterationDependency), static configuration => configuration.IterationDependency, static (configuration, value) => configuration with { IterationDependency = value });

    public static Parameter<NonUniformMutator, CountOrFraction> PositionsParameter { get; } =
        new(nameof(Positions), static configuration => configuration.Positions, static (configuration, value) => configuration with { Positions = value });

    public static Parameter<NonUniformMutator, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static configuration => configuration.MaxDegreeOfParallelism, static (configuration, value) => configuration with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaximumIterationsParameter, IterationDependencyParameter, PositionsParameter, MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
    }

    public ValueArray<ICandidateInvariant<RealVector>> Requires => [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    protected override IMutationExecutor<RealVector> CreateExecutor<TRunSearchState>(
        ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, TRunSearchState> scope)
    {
        return new Executor(MaximumIterations, IterationDependency, Positions, MaxDegreeOfParallelism, scope.SearchSpace, scope.CancellationToken);
    }

    private sealed class Executor(
        int maximumIterations,
        double iterationDependency,
        CountOrFraction positions,
        int maxDegreeOfParallelism,
        BoundedRealVectorSearchSpace searchSpace,
        CancellationToken cancellationToken)
        : MutationExecutor<RealVector>
    {
        private int iteration;

        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random)
        {
            if (parents.Count == 0)
                return [];

            BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(parents[0].Count, searchSpace.Minimum, searchSpace.Maximum);
            var result = BatchExecution.Execute(parents,
                (searchSpace, iteration: Volatile.Read(ref iteration), maximumIterations, iterationDependency, positions),
                static (parent, itemRandom, state) => MutateValidated(parent, itemRandom,
                    state.searchSpace.Minimum, state.searchSpace.Maximum, state.iteration, state.maximumIterations, state.iterationDependency, state.positions),
                random, maxDegreeOfParallelism, cancellationToken);
            AdvanceIteration();
            return result;
        }

        // Concurrent batches may share the executor, so each one advances the iteration exactly once, up to the maximum.
        private void AdvanceIteration()
        {
            var current = Volatile.Read(ref iteration);
            while (current < maximumIterations)
            {
                var observed = Interlocked.CompareExchange(ref iteration, current + 1, current);
                if (observed == current)
                {
                    return;
                }

                current = observed;
            }
        }
    }

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace,
        int currentIteration, int maximumIterations, CountOrFraction positions, double iterationDependency = 5)
    {
        return Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, currentIteration, maximumIterations, positions, iterationDependency);
    }

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum,
        int currentIteration, int maximumIterations, CountOrFraction positions, double iterationDependency = 5)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(currentIteration);
        BoundedRealVectorSearchSpace.ThrowIfInvalidFiniteBounds(candidate.Count, minimum, maximum);
        return MutateValidated(candidate, random, minimum, maximum, currentIteration, maximumIterations, iterationDependency, positions);
    }

    private static RealVector MutateValidated(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum,
        int iteration, int maximumIterations, double iterationDependency, CountOrFraction positions)
    {
        var selectedPositions = random.NextPositions(positions, candidate.Count);
        if (candidate.Count == 0 || iteration >= maximumIterations)
            return candidate;

        var exponent = Math.Pow(1.0 - (double)iteration / maximumIterations, double.IsNaN(iterationDependency) ? 0 : iterationDependency);
        double[] result = [.. candidate];
        foreach (var index in selectedPositions)
        {
            var fraction = 1 - Math.Pow(random.NextDouble(), exponent);
            var bounds = random.NextBool() ? maximum : minimum;
            var bound = bounds.BroadcastAt(index);
            var value = candidate[index];
            result[index] = Math.Clamp((1 - fraction) * value + fraction * bound, Math.Min(value, bound), Math.Max(value, bound));
        }

        return RealVector.FromOwnedArray(result);
    }
}
