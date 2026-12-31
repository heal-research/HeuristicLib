using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Refines only the candidates for which a condition holds and keeps the others.</summary>
/// <param name="Refiner">Runs on the candidates for which the condition holds.</param>
/// <param name="Condition">Decides for each candidate.</param>
[Configuration("ConditionalRefiner")]
public sealed record ConditionalRefiner<TCandidate>(
    IOperator<Refinement, TCandidate> Refiner,
    ICandidateCondition<TCandidate> Condition)
    : Operator<Refinement, TCandidate>, IOperatorContract<TCandidate>
{
    public static Parameter<ConditionalRefiner<TCandidate>, IOperator<Refinement, TCandidate>> RefinerParameter { get; } =
        new(nameof(Refiner), static owner => owner.Refiner, static (owner, value) => owner with { Refiner = value });

    public static Parameter<ConditionalRefiner<TCandidate>, ICandidateCondition<TCandidate>> ConditionParameter { get; } =
        new(nameof(Condition), static owner => owner.Condition, static (owner, value) => owner with { Condition = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [RefinerParameter, ConditionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([Refiner], invariant);

    // A candidate that is kept is in the search space, so it has every invariant already.
    public bool Restores(ICandidateInvariant<TCandidate> invariant) =>
        Condition.HoldsOutsideTheSearchSpace && OperatorContractComposition.Restores([Refiner], invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([Refiner]);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(Refiner), Condition, scope.Problem);

    private sealed class Executor(IRefinementExecutor<TCandidate> matching, ICandidateCondition<TCandidate> condition, IProblem<TCandidate, ISearchSpace<TCandidate>> problem)
        : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
            ConditionalBatch.Run(candidates, candidate => condition.Holds(candidate, problem), random,
                matching.Refine, static (rest, _) => rest);
    }
}

public static class ConditionalRefiner
{
    public static ConditionalRefiner<TCandidate> Create<TCandidate>(IOperator<Refinement, TCandidate> refiner, ICandidateCondition<TCandidate> condition) => new(refiner, condition);
}

public static class ConditionalRefinerExtensions
{
    extension<TCandidate>(IOperator<Refinement, TCandidate> refiner)
    {
        /// <summary>Refines only the candidates for which the condition holds.</summary>
        public ConditionalRefiner<TCandidate> AppliedIf(ICandidateCondition<TCandidate> condition) => ConditionalRefiner.Create(refiner, condition);
    }
}
