using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>
/// Refines the candidates temporarily, evaluates the refined candidates, and returns those objective vectors for the
/// candidates that were passed in.
/// </summary>
/// <remarks>
/// <para>
/// The refined candidates are transient: they are discarded when the evaluation returns and are never written back
/// into the population, the search state or any algorithm result. This is Baldwinian refinement, as opposed to
/// configuring the refiner on the algorithm, which continues the search with the refined candidate.
/// </para>
/// <para>
/// A refiner that changes the population size or order throws here, because this evaluator owes its caller one
/// objective vector per supplied candidate.
/// </para>
/// <para>
/// The evaluations issued here belong to <see cref="Evaluator"/>, so counting, limiting and caching attach in the usual
/// way. Observation uses evaluator configuration identity. Share the evaluator configuration explicitly to share its cache or allowance.
/// </para>
/// </remarks>
[Configuration("RefinementEvaluator")]
public sealed record RefinementEvaluator<TCandidate>
    : Operator<Evaluation, TCandidate>
{
    public RefinementEvaluator(IOperator<Refinement, TCandidate> refiner)
    {
        Refiner = refiner;
    }

    /// <summary>
    /// Gets the refiner that produces the transient candidates being measured.
    /// </summary>
    public IOperator<Refinement, TCandidate> Refiner { get; init; }

    /// <summary>
    /// Gets the evaluator that measures the refined candidates.
    /// </summary>
    /// <remarks>
    /// The default is an unwrapped <see cref="ProblemEvaluator{TCandidate,TSearchSpace,TProblem}"/> and is therefore
    /// invisible to budgets and analysis. Supply the same evaluator configuration the algorithm uses to have these
    /// evaluations counted, limited or served from one shared cache.
    /// </remarks>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = new ProblemEvaluator<TCandidate>();

    public static Parameter<RefinementEvaluator<TCandidate>, IOperator<Refinement, TCandidate>> RefinerParameter { get; } =
        new(nameof(Refiner), static evaluator => evaluator.Refiner, static (evaluator, value) => evaluator with { Refiner = value });

    public static Parameter<RefinementEvaluator<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static evaluator => evaluator.Evaluator, static (evaluator, value) => evaluator with { Evaluator = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [RefinerParameter, EvaluatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var evaluator = scope.Resolve(Evaluator);
        var refiner = scope.Resolve(Refiner);
        return new Executor(evaluator, refiner);
    }

    private sealed class Executor(IEvaluationExecutor<TCandidate> evaluator, IRefinementExecutor<TCandidate> refiner)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return evaluator.Evaluate(Refine(candidates, random), random.Fork(nameof(Evaluator)));
        }

        // A refined neighbor is evaluated instead of the neighbor, so a score of the neighbor says nothing about the result.
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
        {
            return null;
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            return evaluator.EvaluateWithinLimit(Refine(candidates, random), random.Fork(nameof(Evaluator)));
        }

        private IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var refined = refiner.Refine(candidates, random.Fork(nameof(Refiner)));

            // Refiners map a population to a population and are free to change its size. This evaluator is not: it owes
            // its caller one objective vector per supplied candidate, in that order, so it needs a refiner that keeps
            // both. Detecting that here names the cause; letting it through would surface as a miscounted or mispaired
            // objective vector in the algorithm, where the refiner is no longer visible.
            if (refined.Count != candidates.Count)
                throw new InvalidOperationException($"The refiner returned {refined.Count} candidates for {candidates.Count} candidates. Transient refinement measures one refined candidate for each supplied candidate, so its refiner must preserve the population size and order.");

            return refined;
        }
    }
}

public static class RefinementEvaluator
{
    public static RefinementEvaluator<TCandidate> Create<TCandidate>(IOperator<Refinement, TCandidate> refiner) =>
        new(refiner);

    public static RefinementEvaluator<TCandidate> Create<TCandidate>(IOperator<Refinement, TCandidate> refiner, IOperator<Evaluation, TCandidate> evaluator) =>
        new(refiner) { Evaluator = evaluator };
}

public static class RefinementEvaluatorExtensions
{
    extension<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
    {
        public RefinementEvaluator<TCandidate> AppliedAfterRefinement(IOperator<Refinement, TCandidate> refiner) =>
            new RefinementEvaluator<TCandidate>(refiner) { Evaluator = evaluator };
    }
}
