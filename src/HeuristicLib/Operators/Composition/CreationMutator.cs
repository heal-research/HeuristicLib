using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Replaces every parent with a newly created candidate.</summary>
/// <param name="Creator">Creates the replacements.</param>
/// <remarks>At a small rate this gives random immigrants (Grefenstette, 1992).</remarks>
[Configuration("CreationMutator")]
public sealed record CreationMutator<TCandidate>(
    IOperator<Creation, TCandidate> Creator)
    : Operator<Mutation, TCandidate>, IOperatorContract<TCandidate>
{
    public static Parameter<CreationMutator<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static owner => owner.Creator, static (owner, value) => owner with { Creator = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [CreatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([Creator], invariant);

    // A new candidate takes the place of the parent, so whatever was wrong with the parent is gone.
    public bool Restores(ICandidateInvariant<TCandidate> invariant) => Ensures(invariant) == true;

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([Creator]);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(Creator));

    private sealed class Executor(ICreationExecutor<TCandidate> creator) : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) => creator.Create(parents.Count, random);
    }
}

public static class CreationMutator
{
    public static CreationMutator<TCandidate> Create<TCandidate>(IOperator<Creation, TCandidate> creator) => new(creator);
}

public static class CreationMutatorExtensions
{
    extension<TCandidate>(IOperator<Creation, TCandidate> creator)
    {
        /// <summary>Uses the creator as a mutator that replaces each parent with a new candidate.</summary>
        public CreationMutator<TCandidate> AsMutator() => CreationMutator.Create(creator);
    }
}
