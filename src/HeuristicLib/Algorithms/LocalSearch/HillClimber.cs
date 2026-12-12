using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <remarks>
/// <para>
/// A neighbor replaces the current solution only when it is strictly better. The search stops when none of the examined
/// neighbors is, so a neighbor of equal quality does not move it across a plateau. Each batch of neighbors draws from
/// its own fork of the step's generator, keyed by the batch index.
/// </para>
/// <para>
/// An objective without a total order, as an ordinary Pareto multi-objective problem has, is compared by dominance. The
/// search then moves only to neighbors that dominate the current solution, and the best neighbor is one that no other
/// examined neighbor dominates. It never trades one objective for another, so it often stops early and returns one
/// solution rather than a front.
/// </para>
/// </remarks>
public record HillClimber<TCandidate>
    : IterativeAlgorithm<HillClimber<TCandidate>, TCandidate, SingleSolutionState<TCandidate>>
{
    public required IOperator<Creation, TCandidate> Creator { get; init; }
    public required IOperator<Mutation, TCandidate> Mutator { get; init; }
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = HillClimberDefaults.Evaluator<TCandidate>();

    /// <summary>When due, reevaluate the incumbent before examining neighbors. Null disables reevaluation.</summary>
    /// <remarks>If no neighbor improves it, the refreshed incumbent is the final published state.</remarks>
    public ITrigger? Reevaluation { get; init; }

    public IOperator<Refinement, TCandidate>? Refiner { get; init; }

    /// <summary>
    /// Whether a step moves to the best neighbor of the first batch that improves on the current solution, or to the
    /// best neighbor of all batches.
    /// </summary>
    /// <remarks>
    /// First improvement works per batch: it stops at the first batch that holds an improving neighbor and takes that
    /// batch's best neighbor, which need not be the first improving neighbor generated. With a
    /// <see cref="BatchSize"/> of one it takes the first improving neighbor.
    /// </remarks>
    public LocalSearchDirection Direction { get; init; } = HillClimberDefaults.Direction;

    /// <summary>
    /// The largest number of neighbors examined in each step. The expected value is positive.
    /// </summary>
    /// <remarks>
    /// Neighbors are generated in batches of <see cref="BatchSize"/>, and the last batch holds only the neighbors left,
    /// so a step examines no more than this number. Zero or less examines no neighbors, so the search stops after its
    /// initial solution.
    /// </remarks>
    public int MaxNeighbors { get; init; } = HillClimberDefaults.MaxNeighbors;

    /// <summary>
    /// The number of neighbors generated and evaluated together in each batch. The expected value is positive.
    /// </summary>
    /// <remarks>
    /// Sizes below one act as one, a single neighbor per batch. A batch is the unit of
    /// <see cref="LocalSearchDirection.FirstImprovement"/>, so larger batches examine more neighbors before the first
    /// improvement stops a step.
    /// </remarks>
    public int BatchSize { get; init; } = HillClimberDefaults.BatchSize;

    public static Parameter<HillClimber<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static climber => climber.Creator, static (climber, value) => climber with { Creator = value });

    public static Parameter<HillClimber<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static climber => climber.Mutator, static (climber, value) => climber with { Mutator = value });

    public static Parameter<HillClimber<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static climber => climber.Evaluator, static (climber, value) => climber with { Evaluator = value });

    public static Parameter<HillClimber<TCandidate>, ITrigger?> ReevaluationParameter { get; } =
        new(nameof(Reevaluation), static climber => climber.Reevaluation, static (climber, value) => climber with { Reevaluation = value });

    public static Parameter<HillClimber<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static climber => climber.Refiner, static (climber, value) => climber with { Refiner = value });

    public static Parameter<HillClimber<TCandidate>, LocalSearchDirection> DirectionParameter { get; } =
        new(nameof(Direction), static climber => climber.Direction, static (climber, value) => climber with { Direction = value });

    public static Parameter<HillClimber<TCandidate>, int> MaxNeighborsParameter { get; } =
        new(nameof(MaxNeighbors), static climber => climber.MaxNeighbors, static (climber, value) => climber with { MaxNeighbors = value });

    public static Parameter<HillClimber<TCandidate>, int> BatchSizeParameter { get; } =
        new(nameof(BatchSize), static climber => climber.BatchSize, static (climber, value) => climber with { BatchSize = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [CreatorParameter, MutatorParameter, EvaluatorParameter, ReevaluationParameter, RefinerParameter, DirectionParameter, MaxNeighborsParameter, BatchSizeParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IterativeAlgorithmExecutor<SingleSolutionState<TCandidate>> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, SingleSolutionState<TCandidate>> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var reevaluation = Reevaluation is null ? null : scope.CreateChildScope().Resolve(Reevaluation);
        var creator = scope.Resolve(Creator);
        var mutator = scope.Resolve(Mutator);
        var refiner = scope.ResolveOptional(Refiner);
        return new Executor(interceptor, evaluator, reevaluation, creator, mutator, refiner, Direction, MaxNeighbors, Math.Max(BatchSize, 1), scope.Problem);
    }

    private sealed class Executor(
        IInterceptionExecutor<SingleSolutionState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ITriggerExecutor? reevaluation,
        ICreationExecutor<TCandidate> creator,
        IMutationExecutor<TCandidate> mutator,
        IRefinementExecutor<TCandidate>? refiner,
        LocalSearchDirection direction,
        int maxNeighbors,
        int batchSize, IProblem problem)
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
                nextState = CreateInitialState(random);
                return true;
            }

            var incumbent = previousState.EvaluatedCandidate;
            var reevaluated = reevaluation?.IsDue() == true;
            if (reevaluated)
            {
                var score = evaluator.Evaluate([incumbent.Candidate], random.Fork(nameof(Reevaluation)))[0];
                incumbent = incumbent.Candidate.ToEvaluated(score);
            }

            if (TryFindImprovement(incumbent, random, out var improvement))
            {
                nextState = ToState(improvement);
                return true;
            }

            if (!reevaluated)
            {
                nextState = null;
                return false;
            }

            stopAfterReevaluation = true;
            nextState = ToState(incumbent);
            return true;
        }

        private SingleSolutionState<TCandidate> CreateInitialState(IRandomNumberGenerator random)
        {
            var created = creator.Create(1, random.Fork(nameof(Creator)));
            if (refiner is not null)
            {
                created = refiner.Refine(created, random.Fork(nameof(Refiner)));
            }

            var initialSolution = created[0];
            var initialCandidate = initialSolution.ToEvaluated(evaluator.Evaluate([initialSolution], random.Fork(nameof(Evaluator)))[0]);
            return ToState(initialCandidate);
        }

        private bool TryFindImprovement(EvaluatedCandidate<TCandidate> current, IRandomNumberGenerator random, [NotNullWhen(true)] out EvaluatedCandidate<TCandidate>? improvement)
        {
            improvement = null;

            for (int batch = 0, examined = 0, neighborCount = 0; examined < maxNeighbors; batch++, examined += neighborCount)
            {
                // The last batch holds only the neighbors left, so a step never examines more than maxNeighbors.
                neighborCount = Math.Min(batchSize, maxNeighbors - examined);

                // Every batch calls the same operators, so its index keeps it from repeating the neighbors of the first.
                var batchRandom = random.Fork(batch);
                var candidates = mutator.Mutate(Enumerable.Repeat(current.Candidate, neighborCount).ToArray(), batchRandom.Fork(nameof(Mutator)));
                if (refiner is not null)
                {
                    candidates = refiner.Refine(candidates, batchRandom.Fork(nameof(Refiner)));
                }

                var objectiveVectors = evaluator.Evaluate(candidates, batchRandom.Fork(nameof(Evaluator)));
                for (var index = 0; index < objectiveVectors.Count; index++)
                {
                    var incumbent = improvement ?? current;
                    if (objectiveVectors[index].IsBetterThan(incumbent.ObjectiveVector, problem.Objective))
                        improvement = candidates[index].ToEvaluated(objectiveVectors[index]);
                }

                if (improvement is not null && direction == LocalSearchDirection.FirstImprovement)
                {
                    return true;
                }
            }

            return improvement is not null;
        }

        private static SingleSolutionState<TCandidate> ToState(EvaluatedCandidate<TCandidate> solution) => new() { Population = Population.From([solution]) };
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
    /// recommendation and then a search space recommendation. The evaluator comes from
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

        return new()
        {
            Creator = creator!,
            Mutator = mutator!,
            Evaluator = evaluator ?? HillClimberDefaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
            Refiner = refiner,
            Interceptor = interceptor,
            Direction = direction,
            MaxNeighbors = maxNeighbors,
            BatchSize = batchSize
        };
    }

    /// <summary>
    /// Creates a hill climber from a search space's creator and mutator recommendations, with no problem instance.
    /// </summary>
    /// <remarks>
    /// An explicit creator or mutator wins over its search space recommendation. The evaluator comes from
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

        return new()
        {
            Creator = creator!,
            Mutator = mutator!,
            Evaluator = evaluator ?? HillClimberDefaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
            Refiner = refiner,
            Interceptor = interceptor,
            Direction = direction,
            MaxNeighbors = maxNeighbors,
            BatchSize = batchSize
        };
    }

    /// <summary>
    /// Creates a hill climber from the operators it requires, inferring the candidate type from them. Every remaining
    /// member is optional and falls back to <see cref="HillClimberDefaults"/>.
    /// </summary>
    public static HillClimber<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Mutation, TCandidate> mutator,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<SingleSolutionState<TCandidate>>, TCandidate>? interceptor = null,
        LocalSearchDirection direction = HillClimberDefaults.Direction,
        int maxNeighbors = HillClimberDefaults.MaxNeighbors,
        int batchSize = HillClimberDefaults.BatchSize,
        ITrigger? reevaluation = null) =>
        new()
        {
            Creator = creator,
            Mutator = mutator,
            Evaluator = evaluator ?? HillClimberDefaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
            Refiner = refiner,
            Interceptor = interceptor,
            Direction = direction,
            MaxNeighbors = maxNeighbors,
            BatchSize = batchSize
        };

}
