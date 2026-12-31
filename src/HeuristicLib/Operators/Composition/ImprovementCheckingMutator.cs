using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Keeps each mutation only if the criterion counts it as an improvement and otherwise returns the parent.</summary>
/// <remarks>
/// The parents and the offspring are both evaluated here, and the algorithm evaluates the result again. Share one caching
/// evaluator with the algorithm to avoid repeated evaluations.
/// </remarks>
[Configuration("ImprovementCheckingMutator")]
public sealed record ImprovementCheckingMutator<TCandidate> : Operator<Mutation, TCandidate>, IOperatorContract<TCandidate>
{
    public ImprovementCheckingMutator(IOperator<Mutation, TCandidate> mutator)
    {
        Mutator = mutator;
    }

    /// <summary>The mutator whose offspring are accepted or rejected.</summary>
    public IOperator<Mutation, TCandidate> Mutator { get; init; }

    /// <summary>Evaluates the parents and the offspring.</summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = new ProblemEvaluator<TCandidate>();

    /// <summary>Decides whether an offspring is kept.</summary>
    public IImprovementCriterion Criterion { get; init; } = ImprovementChecking.Default;

    public static Parameter<ImprovementCheckingMutator<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static owner => owner.Mutator, static (owner, value) => owner with { Mutator = value });

    public static Parameter<ImprovementCheckingMutator<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static owner => owner.Evaluator, static (owner, value) => owner with { Evaluator = value });

    public static Parameter<ImprovementCheckingMutator<TCandidate>, IImprovementCriterion> CriterionParameter { get; } =
        new(nameof(Criterion), static owner => owner.Criterion, static (owner, value) => owner with { Criterion = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MutatorParameter, EvaluatorParameter, CriterionParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    // It restores nothing, because it can keep the original candidate.
    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([Mutator], invariant);

    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([Mutator]);

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(Mutator), scope.Resolve(Evaluator), Criterion, scope.Problem.Objective);

    private sealed class Executor(IMutationExecutor<TCandidate> mutator, IEvaluationExecutor<TCandidate> evaluator, IImprovementCriterion criterion, ObjectiveDirections objective)
        : MutationExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Mutate(IReadOnlyList<TCandidate> parents, IRandomNumberGenerator random)
        {
            return ImprovementCheckedBatch.Run(parents, batch => mutator.Mutate(batch, random.Fork(nameof(Mutator))), "mutator",
                evaluator, criterion, objective, random.Fork(nameof(Evaluator)));
        }
    }
}

public static class ImprovementCheckingMutator
{
    public static ImprovementCheckingMutator<TCandidate> Create<TCandidate>(IOperator<Mutation, TCandidate> mutator) =>
        new(mutator);

    public static ImprovementCheckingMutator<TCandidate> Create<TCandidate>(IOperator<Mutation, TCandidate> mutator, IImprovementCriterion criterion) =>
        new(mutator) { Criterion = criterion };

    public static ImprovementCheckingMutator<TCandidate> Create<TCandidate>(IOperator<Mutation, TCandidate> mutator, IOperator<Evaluation, TCandidate> evaluator) =>
        new(mutator) { Evaluator = evaluator };

    public static ImprovementCheckingMutator<TCandidate> Create<TCandidate>(IOperator<Mutation, TCandidate> mutator, IOperator<Evaluation, TCandidate> evaluator, IImprovementCriterion criterion) =>
        new(mutator) { Evaluator = evaluator, Criterion = criterion };
}

public static class ImprovementCheckingMutatorExtensions
{
    extension<TCandidate>(IOperator<Mutation, TCandidate> mutator)
    {
        /// <summary>Keeps each mutation only if it improves its parent.</summary>
        public ImprovementCheckingMutator<TCandidate> CheckedForImprovement() =>
            ImprovementCheckingMutator.Create(mutator);

        /// <summary>Keeps each mutation only if it improves its parent.</summary>
        public ImprovementCheckingMutator<TCandidate> CheckedForImprovement(IImprovementCriterion criterion) =>
            ImprovementCheckingMutator.Create(mutator, criterion);

        /// <summary>Keeps each mutation only if it improves its parent.</summary>
        public ImprovementCheckingMutator<TCandidate> CheckedForImprovement(IOperator<Evaluation, TCandidate> evaluator) =>
            ImprovementCheckingMutator.Create(mutator, evaluator);

        /// <summary>Keeps each mutation only if it improves its parent.</summary>
        public ImprovementCheckingMutator<TCandidate> CheckedForImprovement(IOperator<Evaluation, TCandidate> evaluator, IImprovementCriterion criterion) =>
            ImprovementCheckingMutator.Create(mutator, evaluator, criterion);
    }
}
