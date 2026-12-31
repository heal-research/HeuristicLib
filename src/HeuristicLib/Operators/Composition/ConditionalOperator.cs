using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Runs the child on the candidates for which a condition holds and <see cref="Otherwise"/> on the others.</summary>
/// <remarks>
/// The condition is checked for each candidate, before either operator runs. Each operator receives its candidates as one
/// call, and an operator without candidates is not called.
/// </remarks>
[Configuration("ConditionalOperator")]
public sealed record ConditionalOperator<TOperation, TCandidate> : WrappingOperator<TOperation, TCandidate>
    where TOperation : ICandidateInputOperation<TOperation>
{
    public ConditionalOperator(IOperator<TOperation, TCandidate> childOperator, ICandidateCondition<TCandidate> condition, IOperator<TOperation, TCandidate> otherwise) : base(childOperator)
    {
        Condition = condition;
        Otherwise = otherwise;
    }

    /// <summary>Decides for each candidate whether the child runs on it.</summary>
    public ICandidateCondition<TCandidate> Condition { get; init; }

    /// <summary>Runs on the candidates for which the condition does not hold.</summary>
    public IOperator<TOperation, TCandidate> Otherwise { get; init; }

    public static Parameter<ConditionalOperator<TOperation, TCandidate>, ICandidateCondition<TCandidate>> ConditionParameter { get; } =
        new(nameof(Condition), static owner => owner.Condition, static (owner, value) => owner with { Condition = value });

    public static Parameter<ConditionalOperator<TOperation, TCandidate>, IOperator<TOperation, TCandidate>> OtherwiseParameter { get; } =
        new(nameof(Otherwise), static owner => owner.Otherwise, static (owner, value) => owner with { Otherwise = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [ConditionParameter, OtherwiseParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([ChildOperator, Otherwise], invariant);

    // A candidate left to the other operator is in the search space, so it has every invariant already and only has to keep it.
    public override bool Restores(ICandidateInvariant<TCandidate> invariant) =>
        Condition.HoldsOutsideTheSearchSpace && base.Restores(invariant) && Ensures(invariant) == true;

    public override ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([ChildOperator, Otherwise]);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        TOperation.WrapCandidates<TCandidate, TSearchState>(scope.ResolveOperator(ChildOperator),
            new ConditionWrapper(Condition, scope.Problem, scope.ResolveOperator(Otherwise)));

    private sealed class ConditionWrapper(ICandidateCondition<TCandidate> condition, IProblem<TCandidate, ISearchSpace<TCandidate>> problem, IExecutor otherwise)
        : ICandidateInvocationWrapper<TCandidate>
    {
        public IReadOnlyList<TResult> Invoke<TExecutor, TResult>(TExecutor executor, IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random,
            Func<TExecutor, IReadOnlyList<TCandidate>, IRandomNumberGenerator, IReadOnlyList<TResult>> call)
            where TExecutor : class, IExecutor
        {
            var holds = candidates.Select(candidate => condition.Holds(candidate, problem)).ToArray();
            var results = new TResult[candidates.Count];
            RunPart(true, executor, random.Fork(nameof(ChildOperator)));
            RunPart(false, (TExecutor)otherwise, random.Fork(nameof(Otherwise)));
            return results;

            void RunPart(bool part, TExecutor partExecutor, IRandomNumberGenerator partRandom)
            {
                var positions = Enumerable.Range(0, candidates.Count).Where(i => holds[i] == part).ToArray();
                if (positions.Length == 0)
                    return;
                var partResults = call(partExecutor, [.. positions.Select(i => candidates[i])], partRandom);
                if (partResults.Count != positions.Length)
                    throw new InvalidOperationException($"The operator returned {partResults.Count} results for {positions.Length} candidates. A condition needs one result per candidate.");
                foreach (var (index, position) in positions.Index())
                    results[position] = partResults[index];
            }
        }
    }
}

public static class ConditionalOperator
{
    public static ConditionalOperator<TOperation, TCandidate> Create<TOperation, TCandidate>(IOperator<TOperation, TCandidate> childOperator, ICandidateCondition<TCandidate> condition,
        IOperator<TOperation, TCandidate> otherwise)
        where TOperation : ICandidateInputOperation<TOperation> => new(childOperator, condition, otherwise);
}

public static class ConditionalOperatorExtensions
{
    extension<TOperation, TCandidate>(IOperator<TOperation, TCandidate> source)
        where TOperation : ICandidateInputOperation<TOperation>
    {
        /// <summary>Runs this operator on the candidates for which the condition holds and another one on the others.</summary>
        public ConditionalOperator<TOperation, TCandidate> AppliedIf(ICandidateCondition<TCandidate> condition, IOperator<TOperation, TCandidate> otherwise) =>
            ConditionalOperator.Create(source, condition, otherwise);
    }

    extension<TCandidate>(IOperator<Mutation, TCandidate> mutator)
    {
        /// <summary>Mutates only the parents for which the condition holds and keeps the others.</summary>
        public ConditionalOperator<Mutation, TCandidate> AppliedIf(ICandidateCondition<TCandidate> condition) => new(mutator, condition, NoChangeMutator<TCandidate>.Instance);
    }

    extension<TCandidate>(IOperator<Refinement, TCandidate> refiner)
    {
        /// <summary>Refines only the candidates for which the condition holds and keeps the others.</summary>
        public ConditionalOperator<Refinement, TCandidate> AppliedIf(ICandidateCondition<TCandidate> condition) => new(refiner, condition, NoChangeRefiner<TCandidate>.Instance);
    }
}
