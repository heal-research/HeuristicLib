using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>Evaluates the candidates for which a condition holds with one evaluator and the others with another.</summary>
/// <param name="Evaluator">Runs on the candidates for which the condition holds.</param>
/// <param name="Condition">Decides for each candidate.</param>
/// <param name="Otherwise">Runs on the other candidates.</param>
[Configuration("ConditionalEvaluator")]
public sealed record ConditionalEvaluator<TCandidate>(
    IOperator<Evaluation, TCandidate> Evaluator,
    ICandidateCondition<TCandidate> Condition,
    IOperator<Evaluation, TCandidate> Otherwise)
    : Operator<Evaluation, TCandidate>
{
    public static Parameter<ConditionalEvaluator<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static owner => owner.Evaluator, static (owner, value) => owner with { Evaluator = value });

    public static Parameter<ConditionalEvaluator<TCandidate>, ICandidateCondition<TCandidate>> ConditionParameter { get; } =
        new(nameof(Condition), static owner => owner.Condition, static (owner, value) => owner with { Condition = value });

    public static Parameter<ConditionalEvaluator<TCandidate>, IOperator<Evaluation, TCandidate>> OtherwiseParameter { get; } =
        new(nameof(Otherwise), static owner => owner.Otherwise, static (owner, value) => owner with { Otherwise = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [EvaluatorParameter, ConditionParameter, OtherwiseParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope) =>
        new Executor(scope.Resolve(Evaluator), Condition, scope.Problem, scope.Resolve(Otherwise));

    private sealed class Executor(IEvaluationExecutor<TCandidate> matching, ICandidateCondition<TCandidate> condition, IProblem<TCandidate, ISearchSpace<TCandidate>> problem, IEvaluationExecutor<TCandidate> otherwise)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
            ConditionalBatch.Run(candidates, candidate => condition.Holds(candidate, problem), random,
                matching.Evaluate, otherwise.Evaluate);
    }
}

public static class ConditionalEvaluator
{
    public static ConditionalEvaluator<TCandidate> Create<TCandidate>(IOperator<Evaluation, TCandidate> evaluator, ICandidateCondition<TCandidate> condition,
        IOperator<Evaluation, TCandidate> otherwise) => new(evaluator, condition, otherwise);
}

public static class ConditionalEvaluatorExtensions
{
    extension<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
    {
        /// <summary>Evaluates the candidates for which the condition holds and leaves the others to another evaluator.</summary>
        public ConditionalEvaluator<TCandidate> AppliedIf(ICandidateCondition<TCandidate> condition, IOperator<Evaluation, TCandidate> otherwise) =>
            ConditionalEvaluator.Create(evaluator, condition, otherwise);
    }
}
