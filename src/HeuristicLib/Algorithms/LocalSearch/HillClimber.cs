using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.LocalSearch;

/// <summary>Moves to better neighbors of the current solution until there is none.</summary>
/// <remarks>
/// <para>
/// A neighbor replaces the current solution only when it is strictly better. The search stops when no neighbor is, so a
/// neighbor of equal quality does not move it across a plateau. A neighborhood that lists all neighbors, such as every
/// reversal of a segment, therefore ends in a local optimum. A mutator becomes a neighborhood by the number of mutants to
/// examine in each step, see <see cref="SampledNeighborhood{TCandidate}"/>.
/// </para>
/// <para>
/// Where the problem scores the moves of the neighborhood, see <see cref="IScoresMoves{TCandidate,TMove}"/>, a step scores its
/// neighbors and evaluates only the one it moves to. That evaluation is published, and it must agree with the score. The
/// last step, which finds nothing better, checks the best neighbor it saw in the same way. Without scores, or with a
/// <see cref="Refiner"/>, which turns each neighbor into another solution, every neighbor is evaluated in full.
/// </para>
/// <para>
/// A run publishes the solutions it finds, and not a start it was given. From a start that is already a local optimum it
/// publishes no state, unless a <see cref="Reevaluation"/> is due, so a caller that needs a result keeps the start.
/// </para>
/// <para>
/// An objective without a total order, as an ordinary Pareto multi-objective problem has, is compared by dominance. The
/// search then moves only to neighbors that dominate the current solution, and the best neighbor is one that no other
/// examined neighbor dominates. It never trades one objective for another, so it often stops early and returns one
/// solution rather than a front.
/// </para>
/// </remarks>
[Configuration("HillClimber")]
public record HillClimber<TCandidate>
    : IterativeAlgorithm<HillClimber<TCandidate>, TCandidate, SingleSolutionState<TCandidate>>
{
    /// <summary>Creates the solution the search starts from.</summary>
    public required IOperator<Creation, TCandidate> Creator { get; init; }

    /// <summary>The neighbors a step examines.</summary>
    public required IOperator<Exploration, TCandidate> Neighborhood { get; init; }

    /// <summary>Evaluates the start and the neighbors, and scores the neighbors where the problem can.</summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = HillClimberDefaults.Evaluator<TCandidate>();

    /// <summary>
    /// When due, reevaluate the incumbent before examining neighbors. <see langword="null"/>
    /// disables reevaluation.
    /// </summary>
    /// <remarks>If no neighbor improves it, the refreshed incumbent is the final published state.</remarks>
    public ITrigger? Reevaluation { get; init; }

    /// <summary>Refines the start and each neighbor before its evaluation. The search continues with the refined ones.</summary>
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }

    /// <summary>
    /// Whether a step moves to the best neighbor of the first batch that improves on the current solution, or to the
    /// best neighbor of all batches.
    /// </summary>
    /// <remarks>
    /// First improvement works per batch: it stops at the first batch that holds an improving neighbor and takes that
    /// batch's best neighbor, which need not be the first improving neighbor of the neighborhood. With a
    /// <see cref="BatchSize"/> of one it takes the first improving neighbor.
    /// </remarks>
    public LocalSearchDirection Direction { get; init; } = HillClimberDefaults.Direction;

    /// <summary>
    /// The number of neighbors scored or evaluated together in each batch. The expected value is positive.
    /// </summary>
    /// <remarks>
    /// Sizes below one act as one, a single neighbor per batch. A batch is the unit of
    /// <see cref="LocalSearchDirection.FirstImprovement"/>, so larger batches examine more neighbors before the first
    /// improvement stops a step.
    /// </remarks>
    public int BatchSize { get; init; } = HillClimberDefaults.BatchSize;

    public static Parameter<HillClimber<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static climber => climber.Creator, static (climber, value) => climber with { Creator = value });

    public static Parameter<HillClimber<TCandidate>, IOperator<Exploration, TCandidate>> NeighborhoodParameter { get; } =
        new(nameof(Neighborhood), static climber => climber.Neighborhood, static (climber, value) => climber with { Neighborhood = value });

    public static Parameter<HillClimber<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static climber => climber.Evaluator, static (climber, value) => climber with { Evaluator = value });

    public static Parameter<HillClimber<TCandidate>, ITrigger?> ReevaluationParameter { get; } =
        new(nameof(Reevaluation), static climber => climber.Reevaluation, static (climber, value) => climber with { Reevaluation = value });

    public static Parameter<HillClimber<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static climber => climber.Refiner, static (climber, value) => climber with { Refiner = value });

    public static Parameter<HillClimber<TCandidate>, LocalSearchDirection> DirectionParameter { get; } =
        new(nameof(Direction), static climber => climber.Direction, static (climber, value) => climber with { Direction = value });

    public static Parameter<HillClimber<TCandidate>, int> BatchSizeParameter { get; } =
        new(nameof(BatchSize), static climber => climber.BatchSize, static (climber, value) => climber with { BatchSize = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [
        CreatorParameter, NeighborhoodParameter, EvaluatorParameter, ReevaluationParameter, RefinerParameter, DirectionParameter,
        BatchSizeParameter
    ];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IterativeAlgorithmExecutor<SingleSolutionState<TCandidate>> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, SingleSolutionState<TCandidate>> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var reevaluation = Reevaluation is null ? null : scope.CreateChildScope().Resolve(Reevaluation);
        var creator = scope.Resolve(Creator);
        var neighborhood = scope.Resolve(Neighborhood);
        var refiner = scope.ResolveOptional(Refiner);
        return new Executor(
            interceptor, evaluator, reevaluation, creator, neighborhood, refiner, Direction, Math.Max(BatchSize, 1), scope.Problem,
            scope.CancellationToken);
    }

    private sealed class Executor(
        IInterceptionExecutor<SingleSolutionState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ITriggerExecutor? reevaluation,
        ICreationExecutor<TCandidate> creator,
        IExplorationExecutor<TCandidate> neighborhood,
        IRefinementExecutor<TCandidate>? refiner,
        LocalSearchDirection direction,
        int batchSize,
        IProblem problem,
        CancellationToken cancellationToken)
        : IterativeAlgorithmExecutor<SingleSolutionState<TCandidate>>(interceptor)
    {
        private bool stopAfterReevaluation;

        protected override bool IsTerminalState(SingleSolutionState<TCandidate> state, int yieldedStateCount, SingleSolutionState<TCandidate>? previousState, IRandomNumberGenerator random) =>
            stopAfterReevaluation;

        protected override SingleSolutionState<TCandidate> ExecuteStep(SingleSolutionState<TCandidate>? previousState, IRandomNumberGenerator random) =>
            TryExecuteStep(previousState, random, out var nextState)
                ? nextState
                : throw new InvalidOperationException("HillClimber has structurally completed and cannot produce another step.");

        protected override bool TryExecuteStep(SingleSolutionState<TCandidate>? previousState, IRandomNumberGenerator random, [NotNullWhen(true)] out SingleSolutionState<TCandidate>? nextState)
        {
            stopAfterReevaluation = false;
            if (previousState is null)
            {
                // A limit without an evaluation left for the start ends the search before its first state.
                var start = CreateInitialSolution(random);
                nextState = evaluator.EvaluateWithinLimit([start], random.Fork(nameof(Evaluator))) is [var startQuality]
                    ? SingleSolutionState.From(start, startQuality)
                    : null;
                return nextState is not null;
            }

            var incumbent = previousState.EvaluatedCandidate;
            var reevaluated = false;
            // When a limit has no evaluation left for a new quality, the old one stays.
            if (reevaluation?.IsDue() == true
                && evaluator.EvaluateWithinLimit([incumbent.Candidate], random.Fork(nameof(Reevaluation))) is [var quality])
                (incumbent, reevaluated) = (incumbent.Candidate.ToEvaluated(quality), true);

            var improvement = FindImprovement(incumbent, random);
            stopAfterReevaluation = improvement is null && reevaluated;
            nextState = improvement is not null || reevaluated ? SingleSolutionState.From(improvement ?? incumbent) : null;
            return nextState is not null;
        }

        private TCandidate CreateInitialSolution(IRandomNumberGenerator random)
        {
            var created = creator.Create(1, random.Fork(nameof(Creator)));
            return (refiner is null ? created : refiner.Refine(created, random.Fork(nameof(Refiner))))[0];
        }

        private EvaluatedCandidate<TCandidate>? FindImprovement(EvaluatedCandidate<TCandidate> current, IRandomNumberGenerator random)
        {
            return evaluator.FindImprovement(
                GetNeighbors(current.Candidate, random), current, direction, random.Fork(nameof(Evaluator)), problem);
        }

        private IEnumerable<Neighbors<TCandidate>> GetNeighbors(TCandidate current, IRandomNumberGenerator random)
        {
            var refinerRandom = random.Fork(nameof(Refiner));
            foreach (var (batch, neighbors) in neighborhood.Explore(current, batchSize, random.Fork(nameof(Neighborhood))).Index())
            {
                // A large neighborhood takes long to scan, so the climber checks the token itself between batches.
                cancellationToken.ThrowIfCancellationRequested();

                // A refined neighbor is another solution than the one a score would belong to.
                yield return refiner is null
                    ? neighbors
                    : Neighbors.FromBuilt(current, refiner.Refine(neighbors.BuildAll(), refinerRandom.Fork(batch)));
            }
        }
    }
}

public static class HillClimber
{
    /// <summary>
    /// Creates a hill climber for a problem, asking the problem first and its search space second for every required
    /// operator the caller does not supply.
    /// </summary>
    /// <remarks>
    /// The creator and mutator are selected independently. An explicit argument wins, followed by a problem
    /// recommendation and then a search space recommendation. Each step examines <paramref name="maxNeighbors"/> random
    /// mutants. The evaluator comes from
    /// <see cref="HillClimberDefaults"/> when omitted. Other omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static HillClimber<TCandidate> For<TProblem, TCandidate, TSearchSpace>(
        Problem<TProblem, TCandidate, TSearchSpace> problem,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<SingleSolutionState<TCandidate>>, TCandidate>? interceptor = null,
        LocalSearchDirection direction = HillClimberDefaults.Direction,
        int maxNeighbors = HillClimberDefaults.MaxNeighbors,
        int batchSize = HillClimberDefaults.BatchSize,
        ITrigger? reevaluation = null)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var searchSpace = problem.SearchSpace;
        var recommendations = new OperatorRecommendationResolution(problem, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(HillClimber));

        return Create(creator!, mutator!, evaluator, refiner, interceptor,
            direction: direction,
            maxNeighbors: maxNeighbors,
            batchSize: batchSize,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates a hill climber from a search space's creator and mutator recommendations, with no problem instance.
    /// </summary>
    /// <remarks>
    /// An explicit creator or mutator wins over its search space recommendation. Each step examines
    /// <paramref name="maxNeighbors"/> random mutants. The evaluator comes from
    /// <see cref="HillClimberDefaults"/> when omitted. Other omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static HillClimber<TCandidate> For<TCandidate>(
        ISearchSpace<TCandidate> searchSpace,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<SingleSolutionState<TCandidate>>, TCandidate>? interceptor = null,
        LocalSearchDirection direction = HillClimberDefaults.Direction,
        int maxNeighbors = HillClimberDefaults.MaxNeighbors,
        int batchSize = HillClimberDefaults.BatchSize,
        ITrigger? reevaluation = null)
    {
        var recommendations = new OperatorRecommendationResolution(problem: null, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(HillClimber));

        return Create(creator!, mutator!, evaluator, refiner, interceptor,
            direction: direction,
            maxNeighbors: maxNeighbors,
            batchSize: batchSize,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates a hill climber that goes through a neighborhood, asking the problem first and its search space second for the
    /// creator when the caller does not supply one.
    /// </summary>
    /// <exception cref="InvalidOperationException">No creator is given or recommended.</exception>
    public static HillClimber<TCandidate> For<TProblem, TCandidate, TSearchSpace>(
        Problem<TProblem, TCandidate, TSearchSpace> problem,
        IOperator<Exploration, TCandidate> neighborhood,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<SingleSolutionState<TCandidate>>, TCandidate>? interceptor = null,
        LocalSearchDirection direction = HillClimberDefaults.Direction,
        int batchSize = HillClimberDefaults.BatchSize,
        ITrigger? reevaluation = null)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var recommendations = new OperatorRecommendationResolution(problem, problem.SearchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        recommendations.ThrowIfIncomplete(nameof(HillClimber));

        return Create(creator!, neighborhood, evaluator, refiner, interceptor,
            direction: direction,
            batchSize: batchSize,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates a hill climber that goes through a neighborhood, with the search space's creator recommendation when the
    /// caller does not supply one.
    /// </summary>
    /// <exception cref="InvalidOperationException">No creator is given or recommended.</exception>
    public static HillClimber<TCandidate> For<TCandidate>(
        ISearchSpace<TCandidate> searchSpace,
        IOperator<Exploration, TCandidate> neighborhood,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<SingleSolutionState<TCandidate>>, TCandidate>? interceptor = null,
        LocalSearchDirection direction = HillClimberDefaults.Direction,
        int batchSize = HillClimberDefaults.BatchSize,
        ITrigger? reevaluation = null)
    {
        var recommendations = new OperatorRecommendationResolution(problem: null, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        recommendations.ThrowIfIncomplete(nameof(HillClimber));

        return Create(creator!, neighborhood, evaluator, refiner, interceptor,
            direction: direction,
            batchSize: batchSize,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates a hill climber from the operators it requires, inferring the candidate type from them. Every remaining
    /// member is optional and falls back to <see cref="HillClimberDefaults"/>.
    /// </summary>
    /// <remarks>Each step examines <paramref name="maxNeighbors"/> random mutants.</remarks>
    public static HillClimber<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Mutation, TCandidate> mutator,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<SingleSolutionState<TCandidate>>, TCandidate>? interceptor = null,
        LocalSearchDirection direction = HillClimberDefaults.Direction,
        int maxNeighbors = HillClimberDefaults.MaxNeighbors,
        int batchSize = HillClimberDefaults.BatchSize,
        ITrigger? reevaluation = null)
    {
        return Create(creator, mutator.Sampled(maxNeighbors), evaluator, refiner, interceptor,
            direction: direction,
            batchSize: batchSize,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates a hill climber that goes through a neighborhood. Every remaining member is optional and falls back to
    /// <see cref="HillClimberDefaults"/>.
    /// </summary>
    public static HillClimber<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Exploration, TCandidate> neighborhood,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<SingleSolutionState<TCandidate>>, TCandidate>? interceptor = null,
        LocalSearchDirection direction = HillClimberDefaults.Direction,
        int batchSize = HillClimberDefaults.BatchSize,
        ITrigger? reevaluation = null)
    {
        return new()
        {
            Creator = creator,
            Neighborhood = neighborhood,
            Evaluator = evaluator ?? HillClimberDefaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
            Refiner = refiner,
            Interceptor = interceptor,
            Direction = direction,
            BatchSize = batchSize
        };
    }
}
