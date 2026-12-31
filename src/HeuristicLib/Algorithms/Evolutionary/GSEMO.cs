using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// Keeps an archive of candidates that do not dominate each other, and mutates random ones of them in each step (G-SEMO).
/// </summary>
/// <remarks>
/// Described as the global simple evolutionary multi-objective optimizer by Giel (2003), Expected Runtimes of a Simple
/// Multi-Objective Evolutionary Algorithm, Proceedings of the 2003 Congress on Evolutionary Computation. A child with the
/// same objective vector as a member replaces it, as described by Horoba and Neumann (2008), Benefits and Drawbacks for the
/// Use of Epsilon-Dominance in Evolutionary Multi-Objective Optimization, Proceedings of the 10th Annual Conference on
/// Genetic and Evolutionary Computation. In the original, the member stays.
/// <para>
/// The population of each state is the archive. It has no size limit. Every step compares each child with the members and
/// copies the archive into the new state, so steps take longer as it grows.
/// </para>
/// <para>
/// A run that starts from a state continues with its population as the archive. Members of it that dominate each other stay
/// until a child removes them.
/// </para>
/// </remarks>
#pragma warning disable S101
[Configuration("GSEMO")]
public record GSEMO<TCandidate>
#pragma warning restore S101
    : IterativeAlgorithm<GSEMO<TCandidate>, TCandidate, PopulationState<TCandidate>>
{
    /// <summary>Creates the first member of the archive.</summary>
    public required IOperator<Creation, TCandidate> Creator { get; init; }

    /// <summary>Creates the children of each step, each from a random member of the archive.</summary>
    /// <remarks>
    /// Prefer a mutator that can turn any candidate into any other one, such as one that flips each bit with a small
    /// probability. The search can otherwise stop finding new members before it has the whole front.
    /// </remarks>
    public required IOperator<Mutation, TCandidate> Mutator { get; init; }

    /// <summary>Evaluates the first member and the children.</summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = GSEMODefaults.Evaluator<TCandidate>();

    /// <summary>
    /// When due, evaluates all members again before the step and removes those that another member now dominates or
    /// equals. <see langword="null"/> disables reevaluation.
    /// </summary>
    public ITrigger? Reevaluation { get; init; }

    /// <summary>
    /// Refines the first member and the children before they are evaluated, or <see langword="null"/> for no refinement.
    /// </summary>
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }

    /// <summary>
    /// The iteration limit, or <see langword="null"/> for no limit. Creating the first member counts as the first
    /// iteration. The expected value is positive.
    /// </summary>
    /// <remarks>
    /// Every further iteration creates <see cref="BatchSize"/> candidates. A nonpositive limit completes before the first
    /// member is created.
    /// </remarks>
    public int? MaximumIterations { get; init; } = GSEMODefaults.MaximumIterations;

    /// <summary>
    /// The number of children created and evaluated together in each step. The expected value is positive.
    /// </summary>
    /// <remarks>
    /// The original algorithm creates one. A larger batch lets a slow evaluation run in parallel or handle many candidates
    /// at once. All parents of a batch come from the archive before the step, so the search may need more evaluations for
    /// the same front. The children enter the archive one after another. Sizes below one act as one.
    /// </remarks>
    public int BatchSize { get; init; } = GSEMODefaults.BatchSize;

    public static Parameter<GSEMO<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value });

    public static Parameter<GSEMO<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static algorithm => algorithm.Mutator, static (algorithm, value) => algorithm with { Mutator = value });

    public static Parameter<GSEMO<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

    public static Parameter<GSEMO<TCandidate>, ITrigger?> ReevaluationParameter { get; } =
        new(nameof(Reevaluation), static algorithm => algorithm.Reevaluation,
            static (algorithm, value) => algorithm with { Reevaluation = value });

    public static Parameter<GSEMO<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static algorithm => algorithm.Refiner, static (algorithm, value) => algorithm with { Refiner = value });

    public static Parameter<GSEMO<TCandidate>, int?> MaximumIterationsParameter { get; } =
        new(nameof(MaximumIterations), static algorithm => algorithm.MaximumIterations,
            static (algorithm, value) => algorithm with { MaximumIterations = value });

    public static Parameter<GSEMO<TCandidate>, int> BatchSizeParameter { get; } =
        new(nameof(BatchSize), static algorithm => algorithm.BatchSize, static (algorithm, value) => algorithm with { BatchSize = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } =
    [
        CreatorParameter, MutatorParameter, EvaluatorParameter, ReevaluationParameter, RefinerParameter, MaximumIterationsParameter,
        BatchSizeParameter
    ];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IterativeAlgorithmExecutor<PopulationState<TCandidate>> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var reevaluation = Reevaluation is null ? null : scope.CreateChildScope().Resolve(Reevaluation);
        var creator = scope.Resolve(Creator);
        var mutator = scope.Resolve(Mutator);
        var refiner = scope.ResolveOptional(Refiner);
        return new Executor(
            interceptor, evaluator, reevaluation, creator, mutator, refiner, MaximumIterations, Math.Max(BatchSize, 1),
            scope.Problem.Objective);
    }

    private sealed class Executor(
        IInterceptionExecutor<PopulationState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ITriggerExecutor? reevaluation,
        ICreationExecutor<TCandidate> creator,
        IMutationExecutor<TCandidate> mutator,
        IRefinementExecutor<TCandidate>? refiner,
        int? maximumIterations,
        int batchSize,
        ObjectiveDirections objective)
        : IterativeAlgorithmExecutor<PopulationState<TCandidate>>(interceptor)
    {
        protected override bool HasCompleted(int yieldedStateCount, PopulationState<TCandidate>? previousState)
        {
            return yieldedStateCount >= maximumIterations;
        }

        protected override PopulationState<TCandidate> ExecuteStep(
            PopulationState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            if (previousState is null)
                return Population.From(RefineAndEvaluate(creator.Create(1, random.Fork(nameof(Creator))), random)).ToPopulationState();

            IReadOnlyList<EvaluatedCandidate<TCandidate>> archive = previousState.Population.EvaluatedCandidates;
            if (reevaluation?.IsDue() == true)
                archive = Reevaluate(previousState.Population.Candidates, random.Fork(nameof(Reevaluation)));

            var parents = RandomSelector.Select(archive, batchSize, random.Fork("Selection"));
            var children = mutator.Mutate([.. parents.Select(parent => parent.Candidate)], random.Fork(nameof(Mutator)));
            return Population.From(AddAll(archive, RefineAndEvaluate(children, random))).ToPopulationState();
        }

        private IReadOnlyList<EvaluatedCandidate<TCandidate>> RefineAndEvaluate(
            IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            if (refiner is not null)
                candidates = refiner.Refine(candidates, random.Fork(nameof(Refiner)));
            return candidates.ToEvaluated(evaluator.Evaluate(candidates, random.Fork(nameof(Evaluator))));
        }

        // New scores can make members dominate or equal each other, so the archive is built again.
        private List<EvaluatedCandidate<TCandidate>> Reevaluate(IReadOnlyList<TCandidate> members, IRandomNumberGenerator random)
        {
            return AddAll([], members.ToEvaluated(evaluator.Evaluate(members, random)));
        }

        // Each candidate enters unless a member dominates it, and then removes the members that it dominates or equals.
        private List<EvaluatedCandidate<TCandidate>> AddAll(
            IReadOnlyList<EvaluatedCandidate<TCandidate>> archive, IReadOnlyList<EvaluatedCandidate<TCandidate>> candidates)
        {
            List<EvaluatedCandidate<TCandidate>> result = [.. archive];
            foreach (var candidate in candidates)
                DominationCalculator.TryAddToParetoFrontInPlace(result, candidate, objective);
            return result;
        }
    }
}

#pragma warning disable S101
public static class GSEMO
#pragma warning restore S101
{
    /// <summary>
    /// Creates a G-SEMO for a problem, asking the problem first and its search space second for every required operator the
    /// caller does not supply.
    /// </summary>
    /// <remarks>
    /// The creator and mutator are selected independently. An explicit argument wins, followed by a problem recommendation
    /// and then a search space recommendation. The evaluator comes from <see cref="GSEMODefaults"/> when omitted. Other
    /// omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static GSEMO<TCandidate> For<TProblem, TCandidate, TSearchSpace>(
        Problem<TProblem, TCandidate, TSearchSpace> problem,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int? maximumIterations = GSEMODefaults.MaximumIterations,
        int batchSize = GSEMODefaults.BatchSize,
        ITrigger? reevaluation = null)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var recommendations = new OperatorRecommendationResolution(problem, problem.SearchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(GSEMO));

        return Create(creator!, mutator!, evaluator, refiner, interceptor,
            maximumIterations: maximumIterations,
            batchSize: batchSize,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates a G-SEMO from a search space's operator recommendations alone, with no problem instance.
    /// </summary>
    /// <remarks>
    /// The creator and mutator are selected independently. An explicit argument wins over the search space recommendation.
    /// The evaluator comes from <see cref="GSEMODefaults"/> when omitted. Other omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static GSEMO<TCandidate> For<TCandidate>(
        ISearchSpace<TCandidate> searchSpace,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int? maximumIterations = GSEMODefaults.MaximumIterations,
        int batchSize = GSEMODefaults.BatchSize,
        ITrigger? reevaluation = null)
    {
        var recommendations = new OperatorRecommendationResolution(problem: null, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(GSEMO));

        return Create(creator!, mutator!, evaluator, refiner, interceptor,
            maximumIterations: maximumIterations,
            batchSize: batchSize,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates a G-SEMO from the operators it requires, inferring the candidate type from them. Every remaining member is
    /// optional and falls back to <see cref="GSEMODefaults"/>.
    /// </summary>
    public static GSEMO<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Mutation, TCandidate> mutator,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int? maximumIterations = GSEMODefaults.MaximumIterations,
        int batchSize = GSEMODefaults.BatchSize,
        ITrigger? reevaluation = null)
    {
        return new()
        {
            Creator = creator,
            Mutator = mutator,
            Evaluator = evaluator ?? GSEMODefaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
            Refiner = refiner,
            Interceptor = interceptor,
            MaximumIterations = maximumIterations,
            BatchSize = batchSize
        };
    }
}
