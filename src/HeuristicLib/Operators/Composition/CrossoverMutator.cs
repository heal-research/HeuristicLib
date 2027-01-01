using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Crosses every parent with a newly created partner.</summary>
/// <param name="Crossover">Crosses each parent with its partner.</param>
/// <param name="PartnerCreator">Creates one partner for each parent, anew in every call.</param>
/// <remarks>The parent is always the first of the pair. Described as headless chicken crossover by Jones (1995).</remarks>
[Configuration("CrossoverMutator")]
public sealed partial record CrossoverMutator<TCandidate>(
    [property: Parameter] IOperator<Crossover, TCandidate> Crossover,
    [property: Parameter] IOperator<Creation, TCandidate> PartnerCreator)
    : Operator<Mutation, TCandidate>, IOperatorContract<TCandidate>
{
    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => Restores(invariant) ? true : OperatorContractComposition.Ensures([Crossover, PartnerCreator], invariant);

    public bool Restores(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Restores([Crossover], invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([Crossover, PartnerCreator]);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(Crossover), scope.Resolve(PartnerCreator));

    private sealed class Executor(ICrossoverExecutor<TCandidate> crossover, ICreationExecutor<TCandidate> partnerCreator) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            var partners = partnerCreator.Create(parents.Count, random.Fork(nameof(PartnerCreator)));
            if (partners.Count != parents.Count)
                throw new InvalidOperationException($"The creator returned {partners.Count} partners for {parents.Count} parents.");
            return crossover.Cross([.. parents.Zip(partners, Parents.From)], random.Fork(nameof(Crossover)));
        }
    }
}

public static class CrossoverMutator
{
    public static CrossoverMutator<TCandidate> Create<TCandidate>(IOperator<Crossover, TCandidate> crossover, IOperator<Creation, TCandidate> partnerCreator) => new(crossover, partnerCreator);
}

public static class CrossoverMutatorExtensions
{
    extension<TCandidate>(IOperator<Crossover, TCandidate> crossover)
    {
        /// <summary>Uses the crossover as a mutator that crosses each parent with a new partner from the creator.</summary>
        public CrossoverMutator<TCandidate> AsMutator(IOperator<Creation, TCandidate> partnerCreator) => CrossoverMutator.Create(crossover, partnerCreator);
    }
}
