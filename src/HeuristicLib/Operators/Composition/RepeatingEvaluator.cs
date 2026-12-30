using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>
/// Evaluates every candidate repeatedly and aggregates the resulting objective vectors.
/// </summary>
[Configuration("RepeatingEvaluator")]
public sealed record RepeatingEvaluator<TCandidate>
    : WrappingOperator<Evaluation, TCandidate>
{
    /// <summary>
    /// The total number of evaluations performed for each candidate. The expected value is positive.
    /// </summary>
    /// <remarks>Validation rejects zero or less, which leaves no objective vector to aggregate.</remarks>
    public int Repetitions { get; init; }

    /// <summary>Combines the objective vectors of one candidate into one, such as by their mean.</summary>
    public IObjectiveVectorAggregator Aggregator { get; init; } = ObjectiveVectorAggregation.Mean;

    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<RepeatingEvaluator<TCandidate>, int> RepetitionsParameter { get; } =
        new(nameof(Repetitions), static evaluator => evaluator.Repetitions, static (evaluator, value) => evaluator with { Repetitions = value });

    public static Parameter<RepeatingEvaluator<TCandidate>, IObjectiveVectorAggregator> AggregatorParameter { get; } =
        new(nameof(Aggregator), static evaluator => evaluator.Aggregator, static (evaluator, value) => evaluator with { Aggregator = value });

    public static Parameter<RepeatingEvaluator<TCandidate>, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static evaluator => evaluator.MaxDegreeOfParallelism, static (evaluator, value) => evaluator with { MaxDegreeOfParallelism = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [RepetitionsParameter, AggregatorParameter, MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(Repetitions > 0, RepetitionsParameter, "must be positive");
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
        if (Aggregator.RequiresTotalOrder)
            context.RequireTotalOrder(AggregatorParameter);
    }

    public RepeatingEvaluator(IOperator<Evaluation, TCandidate> childOperator, int repetitions)
        : base(childOperator)
    {
        Repetitions = repetitions;
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var childEvaluator = scope.Resolve(ChildOperator);
        return new Executor(childEvaluator, Repetitions, Aggregator, MaxDegreeOfParallelism, scope.Problem, scope.CancellationToken);
    }

    private sealed class Executor(IEvaluationExecutor<TCandidate> childEvaluator, int repetitions, IObjectiveVectorAggregator aggregator, int maxDegreeOfParallelism, IProblem problem, CancellationToken cancellationToken)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return Aggregate(
                Repeat(candidates, random, static (itemRandom, state) => state.childEvaluator.Evaluate(state.candidates, itemRandom)),
                candidates.Count);
        }

        // A candidate counts when every repetition had an evaluation for it.
        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var repetitionResults = Repeat(
                candidates, random, static (itemRandom, state) => state.childEvaluator.EvaluateWithinLimit(state.candidates, itemRandom));
            return Aggregate(repetitionResults, repetitionResults.Min(static results => results.Count));
        }

        private IReadOnlyList<IReadOnlyList<ObjectiveVector>> Repeat(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random,
            Func<IRandomNumberGenerator, (IEvaluationExecutor<TCandidate> childEvaluator, IReadOnlyList<TCandidate> candidates),
                IReadOnlyList<ObjectiveVector>> evaluate)
        {
            return BatchExecution.Execute(
                repetitions,
                (childEvaluator, candidates),
                evaluate,
                random,
                maxDegreeOfParallelism,
                cancellationToken);
        }

        private ObjectiveVector[] Aggregate(IReadOnlyList<IReadOnlyList<ObjectiveVector>> repetitionResults, int count)
        {
            return Enumerable.Range(0, count)
                .Select(candidateIndex =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var objectiveVectors = new ObjectiveVector[repetitions];
                    for (var repetition = 0; repetition < repetitions; repetition++)
                        objectiveVectors[repetition] = repetitionResults[repetition][candidateIndex];

                    return aggregator.Aggregate(objectiveVectors, problem.Objective);
                })
                .ToArray();
        }

        // Repetitions are for evaluations that differ, and their average has no score.
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return null;
        }
    }
}

public static class RepeatingEvaluator
{
    public static RepeatingEvaluator<TCandidate> Create<TCandidate>(IOperator<Evaluation, TCandidate> childEvaluator, int repetitions,
        IObjectiveVectorAggregator? aggregator = null, int maxDegreeOfParallelism = 1)
    {
        return new(childEvaluator, repetitions)
        {
            Aggregator = aggregator ?? ObjectiveVectorAggregation.Mean,
            MaxDegreeOfParallelism = maxDegreeOfParallelism
        };
    }
}

/// <summary>
/// Aggregates the objective vectors produced by repeated evaluations of one candidate.
/// </summary>
public interface IObjectiveVectorAggregator : IConfigurationNode
{
    /// <summary>
    /// Whether the aggregator ranks the objective vectors by the problem's total order, so that the problem must define one.
    /// </summary>
    /// <remarks>
    /// <see cref="RepeatingEvaluator{TCandidate}"/> reports its <c>Aggregator</c> before the run when the problem's
    /// objective defines no total order. An aggregator that brings its own comparer does not need the problem's.
    /// </remarks>
    bool RequiresTotalOrder { get; }

    /// <summary>
    /// Aggregates repeated objective vectors into one objective vector.
    /// </summary>
    /// <param name="objectiveVectors">The objective vectors produced for one candidate. The collection is never empty.</param>
    /// <param name="objectiveDirections">The problem's objective directions and total objective order.</param>
    ObjectiveVector Aggregate(IReadOnlyList<ObjectiveVector> objectiveVectors, ObjectiveDirections objectiveDirections);
}

public static class ObjectiveVectorAggregation
{
    public static MeanObjectiveVectorAggregator Mean { get; } = new();
    public static MedianObjectiveVectorAggregator Median { get; } = new();
    public static BestObjectiveVectorAggregator Best { get; } = new();
    public static WorstObjectiveVectorAggregator Worst { get; } = new();
}

/// <summary>Takes the mean of each objective, which estimates the expected objective vector of the candidate.</summary>
/// <remarks>
/// The mean needs no total order, so it serves every objective. Like the mean of a single objective, it can be a vector
/// that no repetition produced: it estimates the expected outcome and does not claim to be one.
/// </remarks>
[Configuration("MeanObjectiveVectorAggregator")]
public sealed record MeanObjectiveVectorAggregator : IObjectiveVectorAggregator
{
    public bool RequiresTotalOrder => false;

    public ObjectiveVector Aggregate(IReadOnlyList<ObjectiveVector> objectiveVectors, ObjectiveDirections objectiveDirections) =>
        objectiveVectors.Mean();
}

/// <summary>Takes the median of the vectors the repetitions produced, ranked by the problem's total order.</summary>
/// <remarks>
/// An even number of vectors has two middle ones, of which the worse one is taken. Vectors that the order ranks equal
/// are not told apart further, so any of them can be taken. Aggregating throws <see cref="InvalidOperationException"/>
/// for an objective without a total order.
/// </remarks>
[Configuration("MedianObjectiveVectorAggregator")]
public sealed record MedianObjectiveVectorAggregator : IObjectiveVectorAggregator
{
    public bool RequiresTotalOrder => true;

    public ObjectiveVector Aggregate(IReadOnlyList<ObjectiveVector> objectiveVectors, ObjectiveDirections objectiveDirections) =>
        objectiveVectors.Median(objectiveDirections);
}

/// <summary>Takes the best of the vectors the repetitions produced, by the problem's total order.</summary>
/// <remarks>Aggregating throws <see cref="InvalidOperationException"/> for an objective without a total order.</remarks>
[Configuration("BestObjectiveVectorAggregator")]
public sealed record BestObjectiveVectorAggregator : IObjectiveVectorAggregator
{
    public bool RequiresTotalOrder => true;

    public ObjectiveVector Aggregate(IReadOnlyList<ObjectiveVector> objectiveVectors, ObjectiveDirections objectiveDirections) =>
        objectiveVectors.Best(objectiveDirections);
}

/// <summary>Takes the worst of the vectors the repetitions produced, by the problem's total order.</summary>
/// <remarks>Aggregating throws <see cref="InvalidOperationException"/> for an objective without a total order.</remarks>
[Configuration("WorstObjectiveVectorAggregator")]
public sealed record WorstObjectiveVectorAggregator : IObjectiveVectorAggregator
{
    public bool RequiresTotalOrder => true;

    public ObjectiveVector Aggregate(IReadOnlyList<ObjectiveVector> objectiveVectors, ObjectiveDirections objectiveDirections) =>
        objectiveVectors.Worst(objectiveDirections);
}

public static class RepeatingEvaluatorExtensions
{
    extension<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
    {
        public RepeatingEvaluator<TCandidate> AsRepeated(int repetitions) =>
            new(evaluator, repetitions);

        public RepeatingEvaluator<TCandidate> AsRepeated(int repetitions, IObjectiveVectorAggregator aggregator) =>
            new(evaluator, repetitions) { Aggregator = aggregator };

        public RepeatingEvaluator<TCandidate> AsRepeated(int repetitions, int maxDegreeOfParallelism) =>
            new(evaluator, repetitions) { MaxDegreeOfParallelism = maxDegreeOfParallelism };

        public RepeatingEvaluator<TCandidate> AsRepeated(int repetitions, IObjectiveVectorAggregator aggregator, int maxDegreeOfParallelism) =>
            new(evaluator, repetitions) { Aggregator = aggregator, MaxDegreeOfParallelism = maxDegreeOfParallelism };
    }
}
