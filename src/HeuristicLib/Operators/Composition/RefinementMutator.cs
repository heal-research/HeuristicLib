using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Uses a refiner as a mutator.</summary>
/// <param name="Refiner">Refines the parents.</param>
/// <remarks>An algorithm applies its mutation rate, so a refiner that must reach every candidate, such as a repair, belongs in the algorithm's refiner slot.</remarks>
[Configuration("RefinementMutator")]
public sealed record RefinementMutator<TCandidate>(
    IOperator<Refinement, TCandidate> Refiner)
    : Operator<Mutation, TCandidate>, IOperatorContract<TCandidate>
{
    public static Parameter<RefinementMutator<TCandidate>, IOperator<Refinement, TCandidate>> RefinerParameter { get; } =
        new(nameof(Refiner), static owner => owner.Refiner, static (owner, value) => owner with { Refiner = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [RefinerParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([Refiner], invariant);

    public bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Restores([Refiner], invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([Refiner]);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(Refiner));

    private sealed class Executor(IRefinementExecutor<TCandidate> refiner) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) => refiner.Refine(parents, random);
    }
}

public static class RefinementMutator
{
    public static RefinementMutator<TCandidate> Create<TCandidate>(IOperator<Refinement, TCandidate> refiner) => new(refiner);
}

public static class RefinementMutatorExtensions
{
    extension<TCandidate>(IOperator<Refinement, TCandidate> refiner)
    {
        /// <summary>Uses the refiner where a mutator is needed.</summary>
        public RefinementMutator<TCandidate> AsMutator() => RefinementMutator.Create(refiner);
    }
}
