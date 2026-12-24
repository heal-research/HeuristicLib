using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>
/// Stops evaluating once a number of evaluations is reached and returns a fallback objective vector for further
/// candidates.
/// </summary>
[Configuration("LimitEvaluator")]
public sealed record LimitEvaluator<TCandidate>
    : WrappingOperator<Evaluation, TCandidate>
{
    /// <summary>
    /// The number of evaluations from which candidates are no longer evaluated. The expected value is positive.
    /// </summary>
    /// <remarks>
    /// Each executor counts its own evaluations; share this configuration to let several uses draw from one allowance.
    /// Checking and incrementing are separate, so concurrent callers may exceed the limit.
    /// </remarks>
    public int MaxEvaluations { get; init; }

    /// <summary>
    /// Gets the objective vector returned for candidates that are not evaluated because the limit has been reached.
    /// A <see langword="null"/> value uses <see cref="ObjectiveDirections.Worst"/> from the problem.
    /// </summary>
    /// <remarks>
    /// <see cref="ObjectiveDirections.Worst"/> holds the worst value of each objective direction. Under a weighted sum whose
    /// nonzero weights are all negative these values rank best, so the skipped candidates do too. Supply a vector here then.
    /// </remarks>
    public ObjectiveVector? FallbackObjectiveVector { get; init; }

    /// <summary>
    /// Gets whether <see cref="MaxEvaluations"/> is enforced within a batch that would cross the limit.
    /// When <see langword="false"/>, a batch that starts below the limit is evaluated completely.
    /// </summary>
    public bool EnforceLimitWithinBatch { get; init; }

    public static Parameter<LimitEvaluator<TCandidate>, int> MaxEvaluationsParameter { get; } =
        new(nameof(MaxEvaluations), static evaluator => evaluator.MaxEvaluations, static (evaluator, value) => evaluator with { MaxEvaluations = value });

    public static Parameter<LimitEvaluator<TCandidate>, ObjectiveVector?> FallbackObjectiveVectorParameter { get; } =
        new(nameof(FallbackObjectiveVector), static evaluator => evaluator.FallbackObjectiveVector, static (evaluator, value) => evaluator with { FallbackObjectiveVector = value });

    public static Parameter<LimitEvaluator<TCandidate>, bool> EnforceLimitWithinBatchParameter { get; } =
        new(nameof(EnforceLimitWithinBatch), static evaluator => evaluator.EnforceLimitWithinBatch, static (evaluator, value) => evaluator with { EnforceLimitWithinBatch = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [MaxEvaluationsParameter, FallbackObjectiveVectorParameter, EnforceLimitWithinBatchParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public LimitEvaluator(IOperator<Evaluation, TCandidate> childOperator, int maxEvaluations)
        : base(childOperator)
    {
        MaxEvaluations = maxEvaluations;
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var counter = new CountAccumulator();
        var childEvaluator = scope.Resolve(ChildOperator);
        return new Executor(childEvaluator, MaxEvaluations, FallbackObjectiveVector, EnforceLimitWithinBatch, counter, scope.Problem);
    }

    private sealed class Executor(IEvaluationExecutor<TCandidate> childEvaluator, int maxEvaluations, ObjectiveVector? fallbackObjectiveVector, bool enforceLimitWithinBatch, CountAccumulator counter, IProblem problem)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var remainingEvaluations = maxEvaluations - counter.CurrentCount;
            var fallback = fallbackObjectiveVector ?? problem.Objective.Worst;

            if (remainingEvaluations <= 0)
            {
                return Enumerable.Repeat(fallback, candidates.Count).ToArray();
            }

            if (enforceLimitWithinBatch && remainingEvaluations < candidates.Count)
            {
                var candidatesToEvaluate = candidates.Take((int)remainingEvaluations).ToList();
                var evaluated = childEvaluator.Evaluate(candidatesToEvaluate, random);
                counter.IncrementBy(candidatesToEvaluate.Count);
                var skipped = Enumerable.Repeat(fallback, candidates.Count - candidatesToEvaluate.Count);

                return evaluated.Concat(skipped).ToArray();
            }

            var result = childEvaluator.Evaluate(candidates, random);
            counter.IncrementBy(candidates.Count);
            return result;
        }
    }
}

public static class LimitEvaluatorExtensions
{
    extension<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
    {
        public LimitEvaluator<TCandidate> LimitEvaluations(int maxEvaluations, ObjectiveVector? fallbackObjectiveVector = null, bool enforceLimitWithinBatch = false)
        {
            return new(evaluator, maxEvaluations) { FallbackObjectiveVector = fallbackObjectiveVector, EnforceLimitWithinBatch = enforceLimitWithinBatch };
        }
    }
}
