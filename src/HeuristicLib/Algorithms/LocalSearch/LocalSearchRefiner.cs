using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.LocalSearch;

/// <summary>Improves each candidate by a search that starts from it, so that another algorithm can use the search as its refiner.</summary>
/// <remarks>
/// <para>
/// Each candidate gets a search of its own, and the best solution that the search publishes replaces the candidate. A
/// candidate stays as it is when the search finds nothing better, or when a limit of the <see cref="Evaluator"/> has no
/// evaluation left for it.
/// </para>
/// <para>
/// The search has to end by itself, as a hill climber does in a local optimum. Limit any other search, such as with
/// <c>TerminatedAfterIterations</c>. A limit inside <see cref="Search"/>
/// counts for each candidate anew. What all searches have in common, such as a cache or a limit for the whole run, is shared
/// with <c>Sharing</c> on the algorithm that runs.
/// </para>
/// <para>
/// A refiner gets and returns candidates without their qualities. The start is therefore evaluated here, and the result once
/// more by the algorithm around it, unless both share a cache.
/// </para>
/// </remarks>
[Configuration("LocalSearchRefiner")]
public sealed record LocalSearchRefiner<TCandidate, TSearchState> : Operator<Refinement, TCandidate>
    where TSearchState : class, IBestSolutionState<TSearchState, TCandidate>
{
    /// <summary>Gets the search that improves each candidate.</summary>
    public required IAlgorithm<TCandidate, TSearchState> Search { get; init; }

    /// <summary>
    /// Gets the evaluator of the starts. It has to give the same qualities as the evaluator of the <see cref="Search"/>, which
    /// compares its first neighbors with them.
    /// </summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = new ProblemEvaluator<TCandidate>();

    public static Parameter<LocalSearchRefiner<TCandidate, TSearchState>, IAlgorithm<TCandidate, TSearchState>> SearchParameter { get; } =
        new(nameof(Search), static refiner => refiner.Search, static (refiner, value) => refiner with { Search = value });

    public static Parameter<LocalSearchRefiner<TCandidate, TSearchState>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static refiner => refiner.Evaluator, static (refiner, value) => refiner with { Evaluator = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [SearchParameter, EvaluatorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <summary>The search and the evaluator of its starts run on the problem of the run, with the search state of the search.</summary>
    public override ExecutionSignature ChildExecution(ExecutionSignature execution)
    {
        return execution with { SearchState = typeof(TSearchState) };
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        return new Executor(
            () => scope.CreateChildScope().For<TCandidate, TRunSearchSpace, TRunProblem, TSearchState>(scope.Problem).Resolve(Search),
            scope.For<TCandidate, TRunSearchSpace, TRunProblem, TSearchState>(scope.Problem).Resolve(Evaluator),
            scope.Problem.Objective,
            scope.CancellationToken);
    }

    private sealed class Executor(
        Func<IAlgorithmExecutor<TSearchState>> startSearch, IEvaluationExecutor<TCandidate> evaluator, ObjectiveDirections objective,
        CancellationToken cancellationToken)
        : RefinementExecutor<TCandidate>
    {
        public override IReadOnlyList<TCandidate> Refine(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var qualities = evaluator.EvaluateWithinLimit(candidates, random.Fork(nameof(Evaluator)));
            var searchRandom = random.Fork(nameof(Search));
            return candidates
                .Select((candidate, i) => i < qualities.Count
                    ? Improve(candidate.ToEvaluated(qualities[i]), searchRandom.Fork(i))
                    : candidate)
                .ToArray();
        }

        private TCandidate Improve(EvaluatedCandidate<TCandidate> start, IRandomNumberGenerator random)
        {
            return startSearch()
                .RunStreamingAsync(random, TSearchState.StartFrom(start), cancellationToken)
                .ToBlockingEnumerable(cancellationToken)
                .Aggregate(start, (best, state) => state.Best.ObjectiveVector.IsBetterThan(best.ObjectiveVector, objective)
                    ? state.Best
                    : best)
                .Candidate;
        }
    }
}

public static class LocalSearchRefinerExtensions
{
    extension<TCandidate, TSearchState>(IAlgorithm<TCandidate, TSearchState> search)
        where TSearchState : class, IBestSolutionState<TSearchState, TCandidate>
    {
        /// <summary>Returns a refiner that improves each candidate by this search.</summary>
        /// <param name="evaluator">Evaluates the starts, like the evaluator of the search. The default asks the problem.</param>
        public LocalSearchRefiner<TCandidate, TSearchState> AsLocalSearch(IOperator<Evaluation, TCandidate>? evaluator = null)
        {
            return new() { Search = search, Evaluator = evaluator ?? new ProblemEvaluator<TCandidate>() };
        }
    }
}
