using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>
/// Accumulates the Pareto front over every candidate the observed evaluators produce.
/// </summary>
/// <remarks>
/// Each run creates its own front. It merges observations from several evaluators into one front, rather than
/// retaining a front snapshot after every observation. <see cref="ToTable"/> publishes the front for programs that follow the
/// run.
/// </remarks>
public sealed class ParetoFrontAnalyzer<T> : Analyzer<ParetoFront<T>>, IObservationReceiver<EvaluationObservation<T>>
{
    private readonly ValueArray<IOperator<Evaluation, T>> evaluators;

    /// <param name="problemObjective">Directions used to compare all observed objective vectors.</param>
    /// <param name="referencePoint">The reference point retained by the resulting front.</param>
    /// <param name="evaluators">At least one evaluator, matched and deduplicated by reference.</param>
    /// <exception cref="InvalidOperationException"><paramref name="evaluators"/> is empty.</exception>
    public ParetoFrontAnalyzer(ObjectiveDirections problemObjective,
                               ObjectiveVector referencePoint,
                               params IReadOnlyList<IOperator<Evaluation, T>> evaluators)
    {
        if (evaluators.Count == 0)
            throw new InvalidOperationException("An analyzer needs at least one observation source.");

        Objective = problemObjective;
        ReferencePoint = referencePoint;
        this.evaluators = [.. evaluators.Distinct<IOperator<Evaluation, T>>(ReferenceEqualityComparer.Instance)];
    }

    public ObjectiveDirections Objective { get; }
    public ObjectiveVector ReferencePoint { get; }

    protected override IReadOnlyList<ISubstitution> CreateSubstitutions() => [.. evaluators.Select(evaluator => evaluator.Invocations.RecordingInto(this))];

    Action<EvaluationObservation<T>> IObservationReceiver<EvaluationObservation<T>>.CreateRecorder(RunResults results) => Record(results.Result(this));

    /// <inheritdoc/>
    public override ParetoFront<T> CreateExecutionNode(ResolutionScope scope) => new(ReferencePoint, Objective);

    private static Action<EvaluationObservation<T>> Record(ParetoFront<T> front) =>
        observation => front.AddPoints(observation.Candidates.ToEvaluated(observation.ObjectiveVectors));

    /// <summary>
    /// Publishes the front as a table with one row for each point: a <c>candidate</c> column and an <c>objective</c> column for
    /// each objective, with the directions of this analyzer.
    /// </summary>
    /// <param name="name">Unique among the results that are published together.</param>
    /// <param name="converter">Stores a candidate, such as <see cref="RealVectorConverter"/>.</param>
    public ResultProjection ToTable(string name, IConfigurationValueConverter<T> converter)
    {
        return ResultProjection.Create<ParetoFront<T>, EvaluatedCandidate<T>>(name, this, front => front, columns =>
        [
            columns.Structured("candidate", point => point.Candidate, converter),
            .. columns.Objectives("objective", point => point.ObjectiveVector, Objective)
        ]);
    }
}
