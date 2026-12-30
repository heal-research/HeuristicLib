using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib;

/// <summary>Creates independent candidates in batches and keeps the best one. Serves as a baseline for other algorithms.</summary>
/// <remarks>
/// <para>
/// Described as the simple random method by Brooks (1958), A Discussion of Random Methods for Seeking Maxima, Operations
/// Research 6(2). Which candidates are likely depends on the <see cref="Creator"/>.
/// </para>
/// <para>
/// Every batch yields one state with the best candidate so far, and the first of equally good candidates stays. A run
/// that starts from a state keeps that state's candidate until it finds a better one, and has the whole
/// <see cref="MaximumCandidates"/> again. The kept candidate is never evaluated again, so its score can be outdated when
/// the objective changes during a run.
/// </para>
/// <para>
/// An objective without a total order, as an ordinary Pareto multi-objective problem has, is compared by dominance. The
/// search then replaces its candidate only by one that dominates it, and returns one solution rather than a front.
/// </para>
/// </remarks>
[Configuration("RandomSearch")]
public record RandomSearch<TCandidate>
    : IterativeAlgorithm<RandomSearch<TCandidate>, TCandidate, SingleSolutionState<TCandidate>>
{
    /// <summary>Creates the candidates of every batch.</summary>
    public required IOperator<Creation, TCandidate> Creator { get; init; }

    /// <summary>Evaluates the created candidates.</summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = RandomSearchDefaults.Evaluator<TCandidate>();

    /// <summary>Improves every created candidate before it is evaluated. Null leaves the candidates as created.</summary>
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }

    /// <summary>
    /// The number of candidates a run creates. Use <see langword="null"/> to remove the limit. The expected numeric value
    /// is positive.
    /// </summary>
    /// <remarks>
    /// The last batch holds only the candidates left, so a run creates exactly this number unless something else stops it
    /// earlier. Evaluations inside a <see cref="Refiner"/> do not count. Zero or less produces no state.
    /// </remarks>
    public int? MaximumCandidates { get; init; } = RandomSearchDefaults.MaximumCandidates;

    /// <summary>The number of candidates created and evaluated together in each batch. The expected value is positive.</summary>
    /// <remarks>
    /// Terminators and budgets are checked after each batch. Changing the size also changes which candidates a seed
    /// creates. Sizes below one act as one.
    /// </remarks>
    public int BatchSize { get; init; } = RandomSearchDefaults.BatchSize;

    public static Parameter<RandomSearch<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static search => search.Creator, static (search, value) => search with { Creator = value });

    public static Parameter<RandomSearch<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static search => search.Evaluator, static (search, value) => search with { Evaluator = value });

    public static Parameter<RandomSearch<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static search => search.Refiner, static (search, value) => search with { Refiner = value });

    public static Parameter<RandomSearch<TCandidate>, int?> MaximumCandidatesParameter { get; } =
        new(nameof(MaximumCandidates), static search => search.MaximumCandidates, static (search, value) => search with { MaximumCandidates = value });

    public static Parameter<RandomSearch<TCandidate>, int> BatchSizeParameter { get; } =
        new(nameof(BatchSize), static search => search.BatchSize, static (search, value) => search with { BatchSize = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [CreatorParameter, EvaluatorParameter, RefinerParameter, MaximumCandidatesParameter, BatchSizeParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IterativeAlgorithmExecutor<SingleSolutionState<TCandidate>> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, SingleSolutionState<TCandidate>> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var creator = scope.Resolve(Creator);
        var refiner = scope.ResolveOptional(Refiner);
        return new Executor(interceptor, evaluator, creator, refiner, MaximumCandidates, Math.Max(BatchSize, 1), scope.Problem);
    }

    private sealed class Executor(
        IInterceptionExecutor<SingleSolutionState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ICreationExecutor<TCandidate> creator,
        IRefinementExecutor<TCandidate>? refiner,
        int? maximumCandidates,
        int batchSize,
        IProblem problem)
        : IterativeAlgorithmExecutor<SingleSolutionState<TCandidate>>(interceptor)
    {
        // Set by HasCompleted, which the base calls right before each step and which alone knows the number of batches.
        private int nextBatchSize;

        protected override bool HasCompleted(int yieldedStateCount, SingleSolutionState<TCandidate>? previousState)
        {
            var remaining = maximumCandidates is int maximum ? maximum - ((long)yieldedStateCount * batchSize) : batchSize;
            nextBatchSize = (int)Math.Clamp(remaining, 0, batchSize);
            return nextBatchSize == 0;
        }

        protected override SingleSolutionState<TCandidate> ExecuteStep(SingleSolutionState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            var candidates = creator.Create(nextBatchSize, random.Fork(nameof(Creator)));
            if (refiner is not null)
            {
                candidates = refiner.Refine(candidates, random.Fork(nameof(Refiner)));
            }

            var batch = candidates.ToEvaluated(evaluator.Evaluate(candidates, random.Fork(nameof(Evaluator))));
            return batch.Aggregate(previousState?.EvaluatedCandidate ?? batch[0], SelectBetter).ToSingleSolutionState();
        }

        // Keeps the incumbent on a tie and when neither dominates the other.
        private EvaluatedCandidate<TCandidate> SelectBetter(EvaluatedCandidate<TCandidate> incumbent, EvaluatedCandidate<TCandidate> challenger)
        {
            return challenger.ObjectiveVector.IsBetterThan(incumbent.ObjectiveVector, problem.Objective) ? challenger : incumbent;
        }
    }
}

public static class RandomSearch
{
    /// <summary>
    /// Creates a random search for a problem, asking the problem first and its search space second for the creator if the
    /// caller does not supply it.
    /// </summary>
    /// <remarks>
    /// The evaluator comes from <see cref="RandomSearchDefaults"/> when omitted. Other omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No creator is supplied or recommended.</exception>
    public static RandomSearch<TCandidate> For<TProblem, TCandidate, TSearchSpace>(
        Problem<TProblem, TCandidate, TSearchSpace> problem,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<SingleSolutionState<TCandidate>>, TCandidate>? interceptor = null,
        int? maximumCandidates = RandomSearchDefaults.MaximumCandidates,
        int batchSize = RandomSearchDefaults.BatchSize)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var recommendations = new OperatorRecommendationResolution(problem, problem.SearchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        recommendations.ThrowIfIncomplete(nameof(RandomSearch));

        return Create(creator!, evaluator, refiner, interceptor,
            maximumCandidates: maximumCandidates,
            batchSize: batchSize);
    }

    /// <summary>
    /// Creates a random search from a search space's creator recommendation, with no problem instance.
    /// </summary>
    /// <remarks>
    /// An explicit creator wins over the recommendation. The evaluator comes from <see cref="RandomSearchDefaults"/> when
    /// omitted. Other omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No creator is supplied or recommended.</exception>
    public static RandomSearch<TCandidate> For<TCandidate>(
        ISearchSpace<TCandidate> searchSpace,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<SingleSolutionState<TCandidate>>, TCandidate>? interceptor = null,
        int? maximumCandidates = RandomSearchDefaults.MaximumCandidates,
        int batchSize = RandomSearchDefaults.BatchSize)
    {
        var recommendations = new OperatorRecommendationResolution(problem: null, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        recommendations.ThrowIfIncomplete(nameof(RandomSearch));

        return Create(creator!, evaluator, refiner, interceptor,
            maximumCandidates: maximumCandidates,
            batchSize: batchSize);
    }

    /// <summary>
    /// Creates a random search from its creator, inferring the candidate type from it. Every remaining member is optional
    /// and falls back to <see cref="RandomSearchDefaults"/>.
    /// </summary>
    public static RandomSearch<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<SingleSolutionState<TCandidate>>, TCandidate>? interceptor = null,
        int? maximumCandidates = RandomSearchDefaults.MaximumCandidates,
        int batchSize = RandomSearchDefaults.BatchSize)
    {
        return new()
        {
            Creator = creator,
            Evaluator = evaluator ?? RandomSearchDefaults.Evaluator<TCandidate>(),
            Refiner = refiner,
            Interceptor = interceptor,
            MaximumCandidates = maximumCandidates,
            BatchSize = batchSize
        };
    }
}
