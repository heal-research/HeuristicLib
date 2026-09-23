using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// Moves one randomly chosen coordinate toward a randomly chosen bound with a strength that decays over MaximumIterations.
/// Each successful nonempty batch advances the executor's iteration once. Static calls take explicit progress.
/// </summary>
public record MichalewiczNonUniformOnePositionMutator : Mutator<RealVector, BoundedRealVectorSearchSpace>, IOperatorContract<RealVector>
{
    public MichalewiczNonUniformOnePositionMutator(int maximumIterations)
    {
        MaximumIterations = maximumIterations;
    }

    public int MaximumIterations { get; init; }
    public double IterationDependency { get; init; } = 5;
    public ExecutionConcurrency Concurrency { get; init; } = ExecutionConcurrency.Sequential();

    public static Parameter<MichalewiczNonUniformOnePositionMutator, int> MaximumIterationsParameter { get; } =
        new(nameof(MaximumIterations), static configuration => configuration.MaximumIterations, static (configuration, value) => configuration with { MaximumIterations = value });

    public static Parameter<MichalewiczNonUniformOnePositionMutator, double> IterationDependencyParameter { get; } =
        new(nameof(IterationDependency), static configuration => configuration.IterationDependency, static (configuration, value) => configuration with { IterationDependency = value });

    public static Parameter<MichalewiczNonUniformOnePositionMutator, ExecutionConcurrency> ConcurrencyParameter { get; } =
        new(nameof(Concurrency), static configuration => configuration.Concurrency, static (configuration, value) => configuration with { Concurrency = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaximumIterationsParameter, IterationDependencyParameter, ConcurrencyParameter];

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
        return new Executor(MaximumIterations, IterationDependency, Concurrency, scope.SearchSpace);
    }

    private sealed class Executor(
        int maximumIterations,
        double iterationDependency,
        ExecutionConcurrency concurrency,
        BoundedRealVectorSearchSpace searchSpace)
        : MutationExecutor<RealVector>
    {
        private int iteration;

        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random)
        {
            var result = NonUniformMutation.MutateBatch(parents, random, searchSpace, iteration, maximumIterations, iterationDependency, false, concurrency);
            if (parents.Count > 0 && iteration < maximumIterations)
                iteration++;
            return result;
        }
    }

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, int currentIteration, int maximumIterations, double iterationDependency = 5) =>
        Mutate(candidate, random, searchSpace.Minimum, searchSpace.Maximum, currentIteration, maximumIterations, iterationDependency);

    public static RealVector Mutate(RealVector candidate, IRandomNumberGenerator random, RealVector minimum, RealVector maximum, int currentIteration, int maximumIterations, double iterationDependency = 5)
    {
        NonUniformMutation.ValidateProgress(currentIteration, maximumIterations, iterationDependency);
        RealVectorOperatorValidation.FiniteBounds(candidate.Count, minimum, maximum);
        return NonUniformMutation.MutateValidated(candidate, random, minimum, maximum, currentIteration, maximumIterations, iterationDependency, false);
    }
}
