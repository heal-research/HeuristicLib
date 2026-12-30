using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Turns a mutator into a neighborhood: a number of random mutants, drawn anew each time a search explores it.</summary>
/// <remarks>
/// One exploration can hand out the same neighbor twice, and a search that finds no improvement among the mutants has not
/// shown that there is none.
/// <para>
/// Each batch is one call of the mutator. To mix several mutators within a batch, combine them with
/// <see cref="ChoosePerItemOperator{TOperation, TCandidate}"/>. A <see cref="ChoosePerInvocationOperator{TOperation, TCandidate}"/>
/// chooses one mutator for each batch, so the batch size of the search decides how often it chooses.
/// </para>
/// </remarks>
[Configuration("SampledNeighborhood")]
public sealed record SampledNeighborhood<TCandidate> : Operator<Exploration, TCandidate>, IOperatorContract<TCandidate>
{
    public SampledNeighborhood(IOperator<Mutation, TCandidate> mutator, int count)
    {
        Mutator = mutator;
        Count = count;
    }

    /// <summary>Draws the neighbors, each one as a mutant of the current solution.</summary>
    public IOperator<Mutation, TCandidate> Mutator { get; init; }

    /// <summary>The number of mutants of one exploration. The expected value is positive.</summary>
    /// <remarks>Zero or less gives an empty neighborhood, so a local search stops after its initial solution.</remarks>
    public int Count { get; init; }

    public static Parameter<SampledNeighborhood<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static neighborhood => neighborhood.Mutator,
            static (neighborhood, value) => neighborhood with { Mutator = value });

    public static Parameter<SampledNeighborhood<TCandidate>, int> CountParameter { get; } =
        new(nameof(Count), static neighborhood => neighborhood.Count, static (neighborhood, value) => neighborhood with { Count = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MutatorParameter, CountParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([Mutator], invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([Mutator]);

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        return new Executor(scope.Resolve(Mutator), Count);
    }

    private sealed class Executor(IMutationExecutor<TCandidate> mutator, int count) : ExplorationExecutor<TCandidate>
    {
        // Every batch calls the same mutator, so its index keeps it from repeating the mutants of the first.
        public override IEnumerable<Neighbors<TCandidate>> Explore(TCandidate current, int batchSize, IRandomNumberGenerator random)
        {
            for (int batch = 0, left = count; left > 0; batch++, left -= batchSize)
                yield return mutator.DrawNeighbors(current, Math.Min(batchSize, left), random.Fork(batch));
        }
    }
}

public static class SampledNeighborhoodExtensions
{
    extension<TCandidate>(IOperator<Mutation, TCandidate> mutator)
    {
        /// <summary>
        /// Returns the neighborhood of <paramref name="count"/> random mutants, for a search that goes through neighbors.
        /// </summary>
        public SampledNeighborhood<TCandidate> Sampled(int count) => new(mutator, count);
    }
}
