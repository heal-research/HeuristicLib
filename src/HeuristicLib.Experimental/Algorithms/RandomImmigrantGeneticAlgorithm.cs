using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Replacers;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// Genetic algorithm variant that maintains diversity by adding randomly generated immigrants at a fixed generation interval.
/// </summary>
/// <remarks>
/// Reference: Grefenstette, J. J. (1992). Genetic algorithms for changing environments. In R. Männer &amp;
/// B. Manderick (Eds.), <i>Parallel problem solving from nature 2</i> (pp. 139-146). North-Holland.
/// </remarks>
public record RandomImmigrantGeneticAlgorithm<TCandidate, TSearchSpace, TProblem>
    : RandomImmigrantGeneticAlgorithmBase<RandomImmigrantGeneticAlgorithm<TCandidate, TSearchSpace, TProblem>,
        TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    private readonly int immigrantInterval = 1;

    /// <summary>
    /// Gets the generation interval at which immigrants are injected. The initial population is not an immigrant injection.
    /// </summary>
    public int ImmigrantInterval
    {
        get => immigrantInterval;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            immigrantInterval = value;
        }
    }

    public static Parameter<RandomImmigrantGeneticAlgorithm<TCandidate, TSearchSpace, TProblem>, int> ImmigrantIntervalParameter { get; } =
        new(nameof(ImmigrantInterval), static algorithm => algorithm.ImmigrantInterval, static (algorithm, value) => algorithm with { ImmigrantInterval = value });
    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), ImmigrantIntervalParameter];

    protected override RandomImmigrantGeneticAlgorithmExecution<TCandidate, TSearchSpace, TProblem> CreateRandomImmigrantExecution(
        RandomImmigrantExecutionState state,
        TProblem problem,
        IInterceptionExecutor<PopulationState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ICreationExecutor<TCandidate> creator,
        ICreationExecutor<TCandidate> immigrantCreator,
        ICrossoverExecutor<TCandidate> crossover,
        IMutationExecutor<TCandidate> mutator,
        ISelectionExecutor<TCandidate> selector,
        ITerminationExecutor<PopulationState<TCandidate>>? terminator,
        IRefinementExecutor<TCandidate>? refiner,
        int immigrantCount) =>
        new Execution(state, problem, interceptor, evaluator, creator, immigrantCreator, crossover, mutator, selector, terminator, refiner,
            PopulationSize, MaximumGenerations, Elites, immigrantCount, ImmigrantInterval, MutationRate);

    private sealed class Execution(
        RandomImmigrantExecutionState state,
        TProblem problem,
        IInterceptionExecutor<PopulationState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ICreationExecutor<TCandidate> creator,
        ICreationExecutor<TCandidate> immigrantCreator,
        ICrossoverExecutor<TCandidate> crossover,
        IMutationExecutor<TCandidate> mutator,
        ISelectionExecutor<TCandidate> selector,
        ITerminationExecutor<PopulationState<TCandidate>>? terminator,
        IRefinementExecutor<TCandidate>? refiner,
        int populationSize,
        int? maximumGenerations,
        int elites,
        int immigrantCount,
        int immigrantInterval,
        double mutationRate)
        : RandomImmigrantGeneticAlgorithmExecution<TCandidate, TSearchSpace, TProblem>(
            state, problem, interceptor, evaluator, creator, immigrantCreator, crossover, mutator, selector, terminator, refiner,
            populationSize, maximumGenerations, elites, immigrantCount, mutationRate)
    {
        protected override bool ShouldInjectImmigrants() =>
            GeneratedGenerationCount > 0 && GeneratedGenerationCount % immigrantInterval == 0;
    }
}

/// <summary>
/// Genetic algorithm variant that injects random immigrants in the first generated population after an observed dynamic problem epoch change.
/// </summary>
public record ChangeTriggeredRandomImmigrantGeneticAlgorithm<TCandidate, TSearchSpace, TProblem>
    : RandomImmigrantGeneticAlgorithmBase<ChangeTriggeredRandomImmigrantGeneticAlgorithm<TCandidate, TSearchSpace,
        TProblem>, TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
{
    protected override RandomImmigrantGeneticAlgorithmExecution<TCandidate, TSearchSpace, TProblem> CreateRandomImmigrantExecution(
        RandomImmigrantExecutionState state,
        TProblem problem,
        IInterceptionExecutor<PopulationState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ICreationExecutor<TCandidate> creator,
        ICreationExecutor<TCandidate> immigrantCreator,
        ICrossoverExecutor<TCandidate> crossover,
        IMutationExecutor<TCandidate> mutator,
        ISelectionExecutor<TCandidate> selector,
        ITerminationExecutor<PopulationState<TCandidate>>? terminator,
        IRefinementExecutor<TCandidate>? refiner,
        int immigrantCount) =>
        new Execution(state, problem, interceptor, evaluator, creator, immigrantCreator, crossover, mutator, selector, terminator, refiner,
            PopulationSize, MaximumGenerations, Elites, immigrantCount, MutationRate);

    private sealed class Execution(
        RandomImmigrantExecutionState state,
        TProblem problem,
        IInterceptionExecutor<PopulationState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ICreationExecutor<TCandidate> creator,
        ICreationExecutor<TCandidate> immigrantCreator,
        ICrossoverExecutor<TCandidate> crossover,
        IMutationExecutor<TCandidate> mutator,
        ISelectionExecutor<TCandidate> selector,
        ITerminationExecutor<PopulationState<TCandidate>>? terminator,
        IRefinementExecutor<TCandidate>? refiner,
        int populationSize,
        int? maximumGenerations,
        int elites,
        int immigrantCount,
        double mutationRate)
        : RandomImmigrantGeneticAlgorithmExecution<TCandidate, TSearchSpace, TProblem>(
            state, problem, interceptor, evaluator, creator, immigrantCreator, crossover, mutator, selector, terminator, refiner,
            populationSize, maximumGenerations, elites, immigrantCount, mutationRate)
    {

        protected override bool ShouldInjectImmigrants()
        {
            var currentEpoch = problem.CurrentEpoch;
            if (State.LastObservedEpoch is null)
            {
                State.LastObservedEpoch = currentEpoch;
                return false;
            }

            if (currentEpoch == State.LastObservedEpoch)
                return false;

            State.LastObservedEpoch = currentEpoch;
            return true;
        }
    }
}

public record RandomImmigrantGeneticAlgorithm<TCandidate, TSearchSpace>
    : RandomImmigrantGeneticAlgorithm<TCandidate, TSearchSpace, IProblem<TCandidate, TSearchSpace>>
    where TSearchSpace : class, ISearchSpace<TCandidate>;

public record RandomImmigrantGeneticAlgorithm<TCandidate>
    : RandomImmigrantGeneticAlgorithm<TCandidate, ISearchSpace<TCandidate>>;

public static class RandomImmigrantGeneticAlgorithm
{
    public static RandomImmigrantGeneticAlgorithm<TCandidate, TSearchSpace, TProblem> Create<TCandidate, TSearchSpace,
        TProblem>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Crossover, TCandidate> crossover,
        IOperator<Mutation, TCandidate> mutator,
        double mutationRate,
        double immigrantRate,
        IOperator<Selection, TCandidate> selector,
        int populationSize,
        IOperator<Evaluation, TCandidate> evaluator,
        int elites = 1,
        int immigrantInterval = 1,
        IOperator<Creation, TCandidate>? immigrantCreator = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        IOperator<Refinement, TCandidate>? refiner = null)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
    {
        return new()
        {
            Creator = creator,
            ImmigrantCreator = immigrantCreator,
            Crossover = crossover,
            Mutator = mutator,
            MutationRate = mutationRate,
            ImmigrantRate = immigrantRate,
            ImmigrantInterval = immigrantInterval,
            Selector = selector,
            Elites = elites,
            PopulationSize = populationSize,
            Evaluator = evaluator,
            Interceptor = interceptor,
            Refiner = refiner
        };
    }
}

public static class ChangeTriggeredRandomImmigrantGeneticAlgorithm
{
    public static ChangeTriggeredRandomImmigrantGeneticAlgorithm<TCandidate, TSearchSpace, TProblem> Create<TCandidate,
        TSearchSpace, TProblem>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Crossover, TCandidate> crossover,
        IOperator<Mutation, TCandidate> mutator,
        double mutationRate,
        double immigrantRate,
        IOperator<Selection, TCandidate> selector,
        int populationSize,
        IOperator<Evaluation, TCandidate> evaluator,
        int elites = 1,
        IOperator<Creation, TCandidate>? immigrantCreator = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        IOperator<Refinement, TCandidate>? refiner = null)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
    {
        return new()
        {
            Creator = creator,
            ImmigrantCreator = immigrantCreator,
            Crossover = crossover,
            Mutator = mutator,
            MutationRate = mutationRate,
            ImmigrantRate = immigrantRate,
            Selector = selector,
            Elites = elites,
            PopulationSize = populationSize,
            Evaluator = evaluator,
            Interceptor = interceptor,
            Refiner = refiner
        };
    }
}

public abstract record RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>
    : IterativeAlgorithm<TSelf, TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>>
    where TSelf : RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    public required int PopulationSize { get; init; }
    public required IOperator<Creation, TCandidate> Creator { get; init; }

    /// <summary>
    /// Gets the creator used for random immigrants. When unset, <see cref="Creator"/> is reused.
    /// </summary>
    public IOperator<Creation, TCandidate>? ImmigrantCreator { get; init; }

    public required IOperator<Crossover, TCandidate> Crossover { get; init; }
    public required IOperator<Mutation, TCandidate> Mutator { get; init; }
    public IOperator<Termination, TCandidate>? Terminator { get; init; }
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = new ProblemEvaluator<TCandidate>();
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }


    /// <summary>
    /// Gets the generation limit, or <see langword="null"/> for no limit. The expected value is positive.
    /// </summary>
    /// <remarks>A nonpositive limit completes before the first generation is produced.</remarks>
    public int? MaximumGenerations { get; init; }

    public int Elites { get; init; } = 1;

    /// <summary>
    /// Gets the probability that an offspring is mutated. The expected value is in <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// The rate is applied as a threshold against a random value in <c>[0, 1)</c>. A value at most zero, negative
    /// infinity and <c>NaN</c> never mutate; a value at least one and positive infinity always mutate.
    /// </remarks>
    public double MutationRate { get; init; } = 0.1;

    /// <summary>
    /// Gets the share of the configured population size created as random immigrants when immigrant injection is active.
    /// </summary>
    /// <remarks>
    /// The value is rounded to the nearest integer count. Nonpositive values, negative infinity and <c>NaN</c>
    /// disable immigrants; positive infinity creates a full population of immigrants.
    /// </remarks>
    public double ImmigrantRate { get; init; } = 0.1;

    public required IOperator<Selection, TCandidate> Selector { get; init; }

    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, int> PopulationSizeParameter { get; } =
        new(nameof(PopulationSize), static algorithm => algorithm.PopulationSize, static (algorithm, value) => algorithm with { PopulationSize = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, IOperator<Creation, TCandidate>?> ImmigrantCreatorParameter { get; } =
        new(nameof(ImmigrantCreator), static algorithm => algorithm.ImmigrantCreator, static (algorithm, value) => algorithm with { ImmigrantCreator = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, IOperator<Crossover, TCandidate>> CrossoverParameter { get; } =
        new(nameof(Crossover), static algorithm => algorithm.Crossover, static (algorithm, value) => algorithm with { Crossover = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static algorithm => algorithm.Mutator, static (algorithm, value) => algorithm with { Mutator = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, IOperator<Termination, TCandidate>?> TerminatorParameter { get; } =
        new(nameof(Terminator), static algorithm => algorithm.Terminator, static (algorithm, value) => algorithm with { Terminator = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static algorithm => algorithm.Refiner, static (algorithm, value) => algorithm with { Refiner = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, int?> MaximumGenerationsParameter { get; } =
        new(nameof(MaximumGenerations), static algorithm => algorithm.MaximumGenerations, static (algorithm, value) => algorithm with { MaximumGenerations = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, int> ElitesParameter { get; } =
        new(nameof(Elites), static algorithm => algorithm.Elites, static (algorithm, value) => algorithm with { Elites = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, double> MutationRateParameter { get; } =
        new(nameof(MutationRate), static algorithm => algorithm.MutationRate, static (algorithm, value) => algorithm with { MutationRate = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, double> ImmigrantRateParameter { get; } =
        new(nameof(ImmigrantRate), static algorithm => algorithm.ImmigrantRate, static (algorithm, value) => algorithm with { ImmigrantRate = value });
    public static Parameter<RandomImmigrantGeneticAlgorithmBase<TSelf, TCandidate, TSearchSpace, TProblem>, IOperator<Selection, TCandidate>> SelectorParameter { get; } =
        new(nameof(Selector), static algorithm => algorithm.Selector, static (algorithm, value) => algorithm with { Selector = value });
    public new static IReadOnlyList<IParameter> Parameters { get; } = [PopulationSizeParameter, CreatorParameter, ImmigrantCreatorParameter, CrossoverParameter, MutatorParameter, TerminatorParameter, EvaluatorParameter, RefinerParameter, MaximumGenerationsParameter, ElitesParameter, MutationRateParameter, ImmigrantRateParameter, SelectorParameter];
    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IterativeAlgorithmExecutor<PopulationState<TCandidate>> CreateExecutor(ResolutionScope<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>> scope) =>
        CreateRandomImmigrantExecution(new(), scope.Problem, scope.ResolveOptional(Interceptor), scope.Resolve(Evaluator),
            scope.Resolve(Creator), scope.Resolve(ImmigrantCreator ?? Creator), scope.Resolve(Crossover), scope.Resolve(Mutator),
            scope.Resolve(Selector), scope.ResolveOptional(Terminator), scope.ResolveOptional(Refiner),
            CalculateImmigrantCount(PopulationSize, ImmigrantRate));

    protected abstract RandomImmigrantGeneticAlgorithmExecution<TCandidate, TSearchSpace, TProblem> CreateRandomImmigrantExecution(
        RandomImmigrantExecutionState state,
        TProblem problem,
        IInterceptionExecutor<PopulationState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ICreationExecutor<TCandidate> creator,
        ICreationExecutor<TCandidate> immigrantCreator,
        ICrossoverExecutor<TCandidate> crossover,
        IMutationExecutor<TCandidate> mutator,
        ISelectionExecutor<TCandidate> selector,
        ITerminationExecutor<PopulationState<TCandidate>>? terminator,
        IRefinementExecutor<TCandidate>? refiner,
        int immigrantCount);

    private static int CalculateImmigrantCount(int populationSize, double immigrantRate)
    {
        if (populationSize <= 0 || immigrantRate <= 0 || double.IsNaN(immigrantRate))
            return 0;

        if (double.IsPositiveInfinity(immigrantRate))
            return populationSize;

        return Math.Clamp((int)Math.Round(populationSize * immigrantRate), 0, populationSize);
    }
}

public sealed class RandomImmigrantExecutionState
{
    public int GeneratedGenerationCount { get; set; }
    public int? LastObservedEpoch { get; set; }
}

public abstract class RandomImmigrantGeneticAlgorithmExecution<TCandidate, TSearchSpace, TProblem>(
    RandomImmigrantExecutionState state,
        TProblem problem,
    IInterceptionExecutor<PopulationState<TCandidate>>? interceptor,
    IEvaluationExecutor<TCandidate> evaluator,
    ICreationExecutor<TCandidate> creator,
    ICreationExecutor<TCandidate> immigrantCreator,
    ICrossoverExecutor<TCandidate> crossover,
    IMutationExecutor<TCandidate> mutator,
    ISelectionExecutor<TCandidate> selector,
    ITerminationExecutor<PopulationState<TCandidate>>? terminator,
        IRefinementExecutor<TCandidate>? refiner,
    int populationSize,
    int? maximumGenerations,
    int elites,
    int immigrantCount,
    double mutationRate)
    : IterativeAlgorithmExecutor<PopulationState<TCandidate>>(interceptor)
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    protected RandomImmigrantExecutionState State => state;
    protected int GeneratedGenerationCount => state.GeneratedGenerationCount;
    private readonly WeightedRouter<IMutationExecutor<TCandidate>?> mutationRouter = WeightedRouter.AtRate(mutator, mutationRate);

    protected override bool HasCompleted(int yieldedStateCount, PopulationState<TCandidate>? previousState) =>
        maximumGenerations is not null && yieldedStateCount >= maximumGenerations.Value;

    protected override bool IsTerminalState(PopulationState<TCandidate> state, int yieldedStateCount,
                                            PopulationState<TCandidate>? previousState, IRandomNumberGenerator random) =>
        terminator?.IsTerminalState(state, random.Fork("Terminator")) == true;

    protected override PopulationState<TCandidate> ExecuteStep(PopulationState<TCandidate>? previousState, IRandomNumberGenerator random)
    {
        PopulationState<TCandidate> result;
        if (previousState is null)
        {
            var initialSolutions = creator.Create(populationSize, random.Fork("Creator"));
            if (refiner is not null)
                initialSolutions = refiner.Refine(initialSolutions, random.Fork("Refiner"));
            var initialFitnesses = evaluator.Evaluate(initialSolutions, random.Fork("Evaluator"));
            result = Population.From(initialSolutions.ToEvaluated(initialFitnesses)).ToPopulationState();
        }
        else
        {
            result = CreateNextGeneration(previousState, random);
        }

        state.GeneratedGenerationCount++;
        return result;
    }

    protected abstract bool ShouldInjectImmigrants();

    private PopulationState<TCandidate> CreateNextGeneration(PopulationState<TCandidate> previousState, IRandomNumberGenerator random)
    {
        var activeImmigrantCount = ShouldInjectImmigrants() ? immigrantCount : 0;
        var oldPopulation = previousState.Population.EvaluatedCandidates;
        var survivorImmigrantCount = CalculateSurvivorImmigrantCount(populationSize, elites, activeImmigrantCount);
        var offspringSurvivorCount = populationSize - Math.Clamp(elites, 0, populationSize) - survivorImmigrantCount;
        var offspringSize = offspringSurvivorCount * 2;
        var parents = selector
                      .Select(oldPopulation, offspringSize, random.Fork("Selector"))
                      .ToList();
        var offspring = crossover.Cross(parents.ToParents(), random.Fork("Crossover"));
        offspring = mutationRouter.Route(offspring, random.Fork("Mutator"), (selected, batch, batchRandom) => selected is null ? batch : selected.Mutate(batch, batchRandom));
        if (refiner is not null)
            offspring = refiner.Refine(offspring, random.Fork("Refiner"));
        var offspringFitnesses = evaluator.Evaluate(offspring, random.Fork("Evaluator"));
        var offspringPopulation = Population.From(offspring.ToEvaluated(offspringFitnesses)).EvaluatedCandidates;

        if (activeImmigrantCount == 0)
        {
            var nextPopulation = ElitismReplacer.Replace(
                oldPopulation,
                offspringPopulation,
                problem.Objective,
                populationSize,
                elites);
            return Population.From(nextPopulation).ToPopulationState();
        }

        var immigrants = immigrantCreator.Create(activeImmigrantCount, random.Fork("ImmigrantCreator"));
        if (refiner is not null)
            immigrants = refiner.Refine(immigrants, random.Fork("Refiner"));
        var immigrantFitnesses = evaluator.Evaluate(immigrants, random.Fork("Evaluator"));
        var immigrantPopulation = Population.From(immigrants.ToEvaluated(immigrantFitnesses)).EvaluatedCandidates;
        var candidatePopulation = offspringPopulation.Take(offspringSurvivorCount)
                                                     .Concat(immigrantPopulation.Take(survivorImmigrantCount))
                                                     .ToArray();
        var newPopulation = ElitismReplacer.Replace(
            oldPopulation,
            candidatePopulation,
            problem.Objective,
            populationSize,
            elites);
        return Population.From(newPopulation).ToPopulationState();
    }

    private static int CalculateSurvivorImmigrantCount(int populationSize, int elites, int immigrantCount)
    {
        var nonEliteCount = populationSize - Math.Clamp(elites, 0, populationSize);
        return Math.Min(immigrantCount, nonEliteCount);
    }
}
