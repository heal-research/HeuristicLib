using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Uses a mutator as a refiner.</summary>
/// <param name="Mutator">Changes the candidates.</param>
/// <remarks>Nothing makes the result better by itself. Check it for improvement to get a local search.</remarks>
[Configuration("MutationRefiner")]
public sealed partial record MutationRefiner<TCandidate>(
    [property: Parameter] IOperator<Mutation, TCandidate> Mutator)
    : Operator<Refinement, TCandidate>, IOperatorContract<TCandidate>
{
    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([Mutator], invariant);

    public bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Restores([Mutator], invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([Mutator]);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(Mutator));

    private sealed class Executor(IMutationExecutor<TCandidate> mutator) : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) => mutator.Mutate(candidates, random);
    }
}

public static class MutationRefiner
{
    public static MutationRefiner<TCandidate> Create<TCandidate>(IOperator<Mutation, TCandidate> mutator) => new(mutator);
}

public static class MutationRefinerExtensions
{
    extension<TCandidate>(IOperator<Mutation, TCandidate> mutator)
    {
        /// <summary>Uses the mutator where a refiner is needed.</summary>
        public MutationRefiner<TCandidate> AsRefiner() => MutationRefiner.Create(mutator);
    }
}
