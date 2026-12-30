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
    /// Zero or less evaluates no candidate, so every candidate receives <see cref="FallbackObjectiveVector"/>.
    /// Each executor counts its own evaluations; share this configuration to let several uses draw from one allowance.
    /// Checking and incrementing are separate, so concurrent callers may exceed the limit.
    /// </remarks>
    public int MaximumEvaluations { get; init; }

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
    /// Gets whether <see cref="MaximumEvaluations"/> is enforced within a batch that would cross the limit.
    /// When <see langword="false"/>, a batch that starts below the limit is evaluated completely.
    /// </summary>
    /// <remarks>
    /// Scores of neighbors never cross the limit, whatever this value is. They leave one evaluation for the neighbor the
    /// search moves to, so a search may end with one evaluation unused.
    /// </remarks>
    public bool EnforceLimitWithinBatch { get; init; }

    public static Parameter<LimitEvaluator<TCandidate>, int> MaximumEvaluationsParameter { get; } =
        new(nameof(MaximumEvaluations), static evaluator => evaluator.MaximumEvaluations, static (evaluator, value) => evaluator with { MaximumEvaluations = value });

    public static Parameter<LimitEvaluator<TCandidate>, ObjectiveVector?> FallbackObjectiveVectorParameter { get; } =
        new(nameof(FallbackObjectiveVector), static evaluator => evaluator.FallbackObjectiveVector, static (evaluator, value) => evaluator with { FallbackObjectiveVector = value });

    public static Parameter<LimitEvaluator<TCandidate>, bool> EnforceLimitWithinBatchParameter { get; } =
        new(nameof(EnforceLimitWithinBatch), static evaluator => evaluator.EnforceLimitWithinBatch, static (evaluator, value) => evaluator with { EnforceLimitWithinBatch = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [MaximumEvaluationsParameter, FallbackObjectiveVectorParameter, EnforceLimitWithinBatchParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        if (FallbackObjectiveVector is not null)
            context.RequireOneValuePerObjective(FallbackObjectiveVector, FallbackObjectiveVectorParameter);
    }

    public LimitEvaluator(IOperator<Evaluation, TCandidate> childOperator, int maximumEvaluations)
        : base(childOperator)
    {
        MaximumEvaluations = maximumEvaluations;
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var counter = new CountAccumulator();
        var childEvaluator = scope.Resolve(ChildOperator);
        return new Executor(childEvaluator, MaximumEvaluations, FallbackObjectiveVector, EnforceLimitWithinBatch, counter, scope.Problem);
    }

    private sealed class Executor(IEvaluationExecutor<TCandidate> childEvaluator, int maximumEvaluations, ObjectiveVector? fallbackObjectiveVector, bool enforceLimitWithinBatch, CountAccumulator counter, IProblem problem)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var remainingEvaluations = maximumEvaluations - counter.CurrentCount;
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

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var remainingEvaluations = maximumEvaluations - counter.CurrentCount;
            if (remainingEvaluations <= 0)
                return [];

            var covered = enforceLimitWithinBatch ? (int)Math.Min(candidates.Count, remainingEvaluations) : candidates.Count;
            var evaluated = childEvaluator.EvaluateWithinLimit(
                covered == candidates.Count ? candidates : candidates.Take(covered).ToArray(), random);
            counter.IncrementBy(evaluated.Count);
            return evaluated;
        }

        // A scored neighbor takes one evaluation from the allowance, like a neighbor that is built. Scores never take the last
        // one, which stays for the full evaluation of the neighbor the search moves to. When no other one is left, the child
        // is asked about no neighbors, which tells whether it has scores at all. Without scores, a cache around the limit
        // can still know the evaluations.
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            var remainingEvaluations = maximumEvaluations - counter.CurrentCount;
            var scores = childEvaluator.TryScore(
                neighbors.Take((int)Math.Clamp(remainingEvaluations - 1, 0, neighbors.Count)), quality, random);
            counter.IncrementBy(scores?.Count ?? 0);
            return scores;
        }
    }
}

public static class LimitEvaluatorExtensions
{
    extension<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
    {
        public LimitEvaluator<TCandidate> LimitEvaluations(int maximumEvaluations, ObjectiveVector? fallbackObjectiveVector = null, bool enforceLimitWithinBatch = false)
        {
            return new(evaluator, maximumEvaluations) { FallbackObjectiveVector = fallbackObjectiveVector, EnforceLimitWithinBatch = enforceLimitWithinBatch };
        }
    }
}
