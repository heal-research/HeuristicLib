using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Moves selected coordinates toward a randomly chosen bound with a strength that decays over MaximumIterations.
/// Each successful nonempty batch advances the executor's iteration once. Static calls take explicit progress.
/// </summary>
/// <remarks>
/// Described as non-uniform mutation by Michalewicz (1992), Genetic Algorithms + Data Structures = Evolution Programs,
/// Springer.
/// </remarks>
public record NonUniformMutator : Mutator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public NonUniformMutator(int maximumIterations)
    {
        MaximumIterations = maximumIterations;
    }

    public int MaximumIterations { get; init; }
    public double IterationDependency { get; init; } = 5;
    /// <summary>
    /// An integer is an exact count of positions to change, and a count above the vector length changes all of them. A
    /// fraction is a per-position probability, and <c>1.0</c> means all positions.
    /// </summary>
    public CountOrFraction Positions { get; init; } = 1;

    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<NonUniformMutator, int> MaximumIterationsParameter { get; } =
        new(nameof(MaximumIterations), static configuration => configuration.MaximumIterations, static (configuration, value) => configuration with { MaximumIterations = value });

    public static Parameter<NonUniformMutator, double> IterationDependencyParameter { get; } =
        new(nameof(IterationDependency), static configuration => configuration.IterationDependency, static (configuration, value) => configuration with { IterationDependency = value });

    public static Parameter<NonUniformMutator, CountOrFraction> PositionsParameter { get; } =
        new(nameof(Positions), static configuration => configuration.Positions, static (configuration, value) => configuration with { Positions = value });

    public static Parameter<NonUniformMutator, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static configuration => configuration.Concurrency, static (configuration, value) => configuration with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaximumIterationsParameter, IterationDependencyParameter, PositionsParameter, ConcurrencyParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public ValueArray<ICandidateInvariant<RealVector>> Requires => [new RealVectorBounds([-double.MaxValue], [double.MaxValue])];

    public bool? Ensures(ICandidateInvariant<RealVector> invariant) => invariant switch
    {
        RealVectorLength or RealVectorBounds => true,
        _ => null
    };

    protected override IMutationExecutor<RealVector> CreateExecutor<TRunSearchState>(
        ResolutionScope<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, TRunSearchState> scope)
    {
        if (MaximumIterations <= 0 || !double.IsFinite(IterationDependency) || IterationDependency < 0)
            throw new InvalidOperationException("MaximumIterations must be positive and IterationDependency finite and nonnegative.");
        return new Executor(MaximumIterations, IterationDependency, Positions, Concurrency, scope.SearchSpace);
    }

    private sealed class Executor(
        int maximumIterations,
        double iterationDependency,
        CountOrFraction positions,
        ExecutionConcurrency concurrency,
        BoundedRealVectorSearchSpace searchSpace)
        : MutationExecutor<RealVector>
    {
        private int iteration;

        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random)
        {
            if (parents.Count == 0)
                return [];

            RealVectorOperatorValidation.FiniteBounds(parents[0].Count, searchSpace.Minimum, searchSpace.Maximum);
            var result = BatchExecution.Execute(parents,
                (searchSpace, iteration, maximumIterations, iterationDependency, positions),
                static (parent, itemRandom, state) => MutateValidated(parent, itemRandom,
                    state.searchSpace.Minimum, state.searchSpace.Maximum, state.iteration, state.maximumIterations, state.iterationDependency, state.positions),
                random, concurrency);
            if (iteration < maximumIterations)
                iteration++;
            return result;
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
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumIterations);
        ArgumentOutOfRangeException.ThrowIfNegative(currentIteration);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(currentIteration, maximumIterations);
        RealVectorOperatorValidation.Nonnegative(iterationDependency, nameof(iterationDependency));
        RealVectorOperatorValidation.FiniteBounds(candidate.Count, minimum, maximum);
        return MutateValidated(candidate, random, minimum, maximum, currentIteration, maximumIterations, iterationDependency, positions);
    }

    private static RealVector MutateValidated(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum,
        int iteration, int maximumIterations, double iterationDependency, CountOrFraction positions)
    {
        var selectedPositions = random.NextPositions(positions, candidate.Count);
        if (candidate.Count == 0 || iteration == maximumIterations)
            return candidate;

        var exponent = Math.Pow(1.0 - (double)iteration / maximumIterations, iterationDependency);
        var result = candidate.ToArray();
        foreach (var index in selectedPositions)
        {
            var fraction = 1 - Math.Pow(random.NextDouble(), exponent);
            var bounds = random.NextBool() ? maximum : minimum;
            var bound = bounds[bounds.Count == 1 ? 0 : index];
            var value = candidate[index];
            result[index] = Math.Clamp((1 - fraction) * value + fraction * bound, Math.Min(value, bound), Math.Max(value, bound));
        }

        return RealVector.FromOwnedArray(result);
    }
}
