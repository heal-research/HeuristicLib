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
public sealed partial record RefinementEvaluator<TCandidate>
    : Operator<Evaluation, TCandidate>
{
    public RefinementEvaluator(IOperator<Refinement, TCandidate> refiner)
    {
        Refiner = refiner;
    }

    /// <summary>
    /// Gets the refiner that produces the transient candidates being measured.
    /// </summary>
    [Parameter]
    public IOperator<Refinement, TCandidate> Refiner { get; init; }

    /// <summary>
    /// Gets the evaluator that measures the refined candidates.
    /// </summary>
    /// <remarks>
    /// The default is an unwrapped <see cref="ProblemEvaluator{TCandidate,TSearchSpace,TProblem}"/> and is therefore
    /// invisible to budgets and analysis. Supply the same evaluator configuration the algorithm uses to have these
    /// evaluations counted, limited or served from one shared cache.
    /// </remarks>
    [Parameter]
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = new ProblemEvaluator<TCandidate>();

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
            var refined = refiner.Refine(candidates, random.Fork(nameof(Refiner)));

            // Refiners map a population to a population and are free to change its size. This evaluator is not: it owes
            // its caller one objective vector per supplied candidate, in that order, so it needs a refiner that keeps
            // both. Detecting that here names the cause; letting it through would surface as a miscounted or mispaired
            // objective vector in the algorithm, where the refiner is no longer visible.
            if (refined.Count != candidates.Count)
                throw new InvalidOperationException($"The refiner returned {refined.Count} candidates for {candidates.Count} candidates. Transient refinement measures one refined candidate for each supplied candidate, so its refiner must preserve the population size and order.");

            return evaluator.Evaluate(refined, random.Fork(nameof(Evaluator)));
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
