using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Mutates only the parents for which a condition holds and keeps the others.</summary>
/// <param name="Mutator">Runs on the candidates for which the condition holds.</param>
/// <param name="Condition">Decides for each candidate.</param>
[Configuration("ConditionalMutator")]
public sealed record ConditionalMutator<TCandidate>(
    IOperator<Mutation, TCandidate> Mutator,
    ICandidateCondition<TCandidate> Condition)
    : Operator<Mutation, TCandidate>, IOperatorContract<TCandidate>
{
    public static Parameter<ConditionalMutator<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static owner => owner.Mutator, static (owner, value) => owner with { Mutator = value });

    public static Parameter<ConditionalMutator<TCandidate>, ICandidateCondition<TCandidate>> ConditionParameter { get; } =
        new(nameof(Condition), static owner => owner.Condition, static (owner, value) => owner with { Condition = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MutatorParameter, ConditionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([Mutator], invariant);

    // A candidate that is kept is in the search space, so it has every invariant already.
    public bool Restores(ICandidateInvariant<TCandidate> invariant) =>
        Condition.HoldsOutsideTheSearchSpace && OperatorContractComposition.Restores([Mutator], invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([Mutator]);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(Mutator), Condition, scope.Problem);

    private sealed class Executor(IMutationExecutor<TCandidate> matching, ICandidateCondition<TCandidate> condition, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random) =>
            ConditionalBatch.Run(parents, candidate => condition.Holds(candidate, problem), random,
                matching.Mutate, static (rest, _) => rest);
    }
}

public static class ConditionalMutator
{
    public static ConditionalMutator<TCandidate> Create<TCandidate>(IOperator<Mutation, TCandidate> mutator, ICandidateCondition<TCandidate> condition) => new(mutator, condition);
}

public static class ConditionalMutatorExtensions
{
    extension<TCandidate>(IOperator<Mutation, TCandidate> mutator)
    {
        /// <summary>Mutates only the parents for which the condition holds.</summary>
        public ConditionalMutator<TCandidate> AppliedIf(ICandidateCondition<TCandidate> condition) => ConditionalMutator.Create(mutator, condition);
    }
}
