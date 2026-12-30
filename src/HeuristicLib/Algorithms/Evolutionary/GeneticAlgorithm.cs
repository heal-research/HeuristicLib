using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Evolves a population by selecting parents, crossing them and mutating some of the offspring.</summary>
[Configuration("GeneticAlgorithm")]
public record GeneticAlgorithm<TCandidate>
    : IterativeAlgorithm<GeneticAlgorithm<TCandidate>, TCandidate, PopulationState<TCandidate>>
{
    /// <summary>The number of candidates in each population. The expected value is positive.</summary>
    /// <remarks>Validation rejects zero or less, which leaves no population to evolve.</remarks>
    public int PopulationSize { get; init; } = GeneticAlgorithmDefaults.PopulationSize;

    /// <summary>Creates the initial population.</summary>
    public required IOperator<Creation, TCandidate> Creator { get; init; }

    /// <summary>Combines two selected parents into each offspring.</summary>
    public required IOperator<Crossover, TCandidate> Crossover { get; init; }

    /// <summary>Mutates offspring, each with the probability <see cref="MutationRate"/>.</summary>
    public required IOperator<Mutation, TCandidate> Mutator { get; init; }

    /// <summary>
    /// Ends the run after the first state for which it fires, or <see langword="null"/> for no terminator.
    /// </summary>
    public IOperator<Termination, TCandidate>? Terminator { get; init; }

    /// <summary>Evaluates the initial population and the offspring.</summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = GeneticAlgorithmDefaults.Evaluator<TCandidate>();

    /// <summary>
    /// When due, evaluate the retained population once before selection. <see langword="null"/>
    /// disables reevaluation.
    /// </summary>
    public ITrigger? Reevaluation { get; init; }

    /// <summary>
    /// Refines the initial population and the offspring before they are evaluated, or <see langword="null"/> for no
    /// refinement.
    /// </summary>
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }

    /// <summary>
    /// Gets the generation limit, or <see langword="null"/> for no limit. The expected value is positive.
    /// </summary>
    /// <remarks>A nonpositive limit completes before the first generation is produced.</remarks>
    public int? MaximumGenerations { get; init; } = GeneticAlgorithmDefaults.MaximumGenerations;

    /// <summary>
    /// Gets the best candidates of the previous population that can survive into the next one. An integer is an exact count,
    /// which is expected to be nonnegative and below <see cref="PopulationSize"/>. A fraction is a share of
    /// <see cref="PopulationSize"/>, rounded up and expected in <c>[0, 1]</c>, so <c>0.05</c> keeps five percent.
    /// </summary>
    /// <remarks>
    /// An elite loses its place only to better offspring, and only when there are more offspring than the elites leave places
    /// for. That takes a larger <see cref="NumberOfOffspring"/>, or elites that take every place.
    /// <para>
    /// <see cref="CountOrFraction.ToCount"/> describes the rounding, by which a positive share keeps at least one candidate.
    /// A value at most zero and <c>NaN</c> keep none. A larger value keeps at most <see cref="PopulationSize"/> candidates.
    /// </para>
    /// </remarks>
    public CountOrFraction Elites { get; init; } = GeneticAlgorithmDefaults.Elites;

    /// <summary>
    /// Gets the number of offspring created each generation, or <see langword="null"/> to create one for every place that the
    /// <see cref="Elites"/> leave. An integer is an exact count. A fraction is a multiple of <see cref="PopulationSize"/>,
    /// rounded up, so <c>1.0</c> creates as many offspring as the population has members. Both are expected to be positive,
    /// and to fill the places that the elites leave.
    /// </summary>
    /// <remarks>
    /// The best <see cref="PopulationSize"/> of the elites and the offspring survive. With <see langword="null"/>, there are no
    /// more of them than places, so all survive. If the elites take every place, one offspring is still created and competes
    /// with them. Validation rejects a number that is not positive or leaves places empty, and an infinite one.
    /// </remarks>
    public CountOrFraction? NumberOfOffspring { get; init; }

    /// <summary>
    /// Gets the probability that an offspring is mutated. The expected value is in <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// The rate is applied as a threshold against a random value in <c>[0, 1)</c>. A value at most zero, negative
    /// infinity and <c>NaN</c> never mutate; a value at least one and positive infinity always mutate.
    /// </remarks>
    public double MutationRate { get; init; } = GeneticAlgorithmDefaults.MutationRate;

    /// <summary>Selects two parents for each offspring.</summary>
    public IOperator<Selection, TCandidate> Selector { get; init; } = GeneticAlgorithmDefaults.Selector<TCandidate>();

    public static Parameter<GeneticAlgorithm<TCandidate>, int> PopulationSizeParameter { get; } =
        new(nameof(PopulationSize), static algorithm => algorithm.PopulationSize, static (algorithm, value) => algorithm with { PopulationSize = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, IOperator<Crossover, TCandidate>> CrossoverParameter { get; } =
        new(nameof(Crossover), static algorithm => algorithm.Crossover, static (algorithm, value) => algorithm with { Crossover = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static algorithm => algorithm.Mutator, static (algorithm, value) => algorithm with { Mutator = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, IOperator<Termination, TCandidate>?> TerminatorParameter { get; } =
        new(nameof(Terminator), static algorithm => algorithm.Terminator, static (algorithm, value) => algorithm with { Terminator = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, ITrigger?> ReevaluationParameter { get; } =
        new(nameof(Reevaluation), static algorithm => algorithm.Reevaluation, static (algorithm, value) => algorithm with { Reevaluation = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static algorithm => algorithm.Refiner, static (algorithm, value) => algorithm with { Refiner = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, int?> MaximumGenerationsParameter { get; } =
        new(nameof(MaximumGenerations), static algorithm => algorithm.MaximumGenerations, static (algorithm, value) => algorithm with { MaximumGenerations = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, CountOrFraction> ElitesParameter { get; } =
        new(nameof(Elites), static algorithm => algorithm.Elites, static (algorithm, value) => algorithm with { Elites = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, CountOrFraction?> NumberOfOffspringParameter { get; } =
        new(nameof(NumberOfOffspring), static algorithm => algorithm.NumberOfOffspring, static (algorithm, value) => algorithm with { NumberOfOffspring = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, double> MutationRateParameter { get; } =
        new(nameof(MutationRate), static algorithm => algorithm.MutationRate, static (algorithm, value) => algorithm with { MutationRate = value });

    public static Parameter<GeneticAlgorithm<TCandidate>, IOperator<Selection, TCandidate>> SelectorParameter { get; } =
        new(nameof(Selector), static algorithm => algorithm.Selector, static (algorithm, value) => algorithm with { Selector = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PopulationSizeParameter, CreatorParameter, CrossoverParameter, MutatorParameter, TerminatorParameter, EvaluatorParameter, ReevaluationParameter, RefinerParameter, MaximumGenerationsParameter, ElitesParameter, NumberOfOffspringParameter, MutationRateParameter, SelectorParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(PopulationSize > 0, PopulationSizeParameter, "must be positive");
        if (Elites.ToCount(referenceCount: 1) > 0)
            context.RequireTotalOrder(ElitesParameter);

        if (NumberOfOffspring is not CountOrFraction numberOfOffspring)
            return;

        var isPositive = numberOfOffspring.ToCount(referenceCount: 1) > 0;
        var isFinite = numberOfOffspring.Fraction is not double.PositiveInfinity;
        context.Require(isPositive, NumberOfOffspringParameter, "must be positive");
        context.Require(isFinite, NumberOfOffspringParameter, "must be finite");
        if (PopulationSize <= 0 || !isPositive || !isFinite)
            return;

        var offspring = numberOfOffspring.ToCount(PopulationSize);
        var elites = Math.Clamp(Elites.ToCount(PopulationSize), 0, PopulationSize);
        context.Require(offspring >= PopulationSize - elites, NumberOfOffspringParameter, $"must fill the {nameof(PopulationSize)} together with the {nameof(Elites)}");
        if (offspring > PopulationSize)
            context.RequireTotalOrder(NumberOfOffspringParameter);
    }

    protected override IterativeAlgorithmExecutor<PopulationState<TCandidate>> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var reevaluation = Reevaluation is null ? null : scope.CreateChildScope().Resolve(Reevaluation);
        var creator = scope.Resolve(Creator);
        var crossover = scope.Resolve(Crossover);
        var mutator = scope.Resolve(Mutator);
        var selector = scope.Resolve(Selector);
        var terminator = scope.ResolveOptional(Terminator);
        var refiner = scope.ResolveOptional(Refiner);
        return new Executor(interceptor, evaluator, reevaluation, creator, crossover, mutator, selector, terminator, refiner,
            PopulationSize, MaximumGenerations, Math.Clamp(Elites.ToCount(PopulationSize), 0, PopulationSize), NumberOfOffspring?.ToCount(PopulationSize), MutationRate, scope.Problem);
    }

    private sealed class Executor(
        IInterceptionExecutor<PopulationState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ITriggerExecutor? reevaluation,
        ICreationExecutor<TCandidate> creator,
        ICrossoverExecutor<TCandidate> crossover,
        IMutationExecutor<TCandidate> mutator,
        ISelectionExecutor<TCandidate> selector,
        ITerminationExecutor<PopulationState<TCandidate>>? terminator,
        IRefinementExecutor<TCandidate>? refiner,
        int populationSize,
        int? maximumGenerations,
        int elites,
        int? numberOfOffspring,
        double mutationRate, IProblem problem)
        : IterativeAlgorithmExecutor<PopulationState<TCandidate>>(interceptor)
    {
        private readonly WeightedRouter<IMutationExecutor<TCandidate>?> mutationRouter = WeightedRouter.AtRate(mutator, mutationRate);

        protected override bool HasCompleted(int yieldedStateCount, PopulationState<TCandidate>? previousState) =>
            maximumGenerations is not null && yieldedStateCount >= maximumGenerations.Value;

        protected override bool IsTerminalState(PopulationState<TCandidate> state, int yieldedStateCount, PopulationState<TCandidate>? previousState, IRandomNumberGenerator random) =>
            terminator?.IsTerminalState(state, random) == true;

        protected override PopulationState<TCandidate> ExecuteStep(PopulationState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            if (previousState is null)
            {
                var initialSolutions = creator.Create(populationSize, random.Fork(nameof(Creator)));
                if (refiner is not null)
                {
                    initialSolutions = refiner.Refine(initialSolutions, random.Fork(nameof(Refiner)));
                }

                var initialObjectiveVectors = evaluator.Evaluate(initialSolutions, random.Fork(nameof(Evaluator)));
                return Population.From(initialSolutions.ToEvaluated(initialObjectiveVectors)).ToPopulationState();
            }

            IReadOnlyList<EvaluatedCandidate<TCandidate>> oldPopulation = previousState.Population.EvaluatedCandidates;
            if (reevaluation?.IsDue() == true)
            {
                var candidates = previousState.Population.Candidates;
                oldPopulation = candidates.ToEvaluated(evaluator.Evaluate(candidates, random.Fork(nameof(Reevaluation))));
            }

            var offspringCount = numberOfOffspring ?? Math.Max(populationSize - Math.Min(elites, oldPopulation.Count), 1);
            var parents = selector.Select(oldPopulation, checked(offspringCount * 2), random.Fork(nameof(Selector)));
            var offspring = crossover.Cross(parents.ToParents(), random.Fork(nameof(Crossover)));
            offspring = mutationRouter.Route(offspring, random.Fork(nameof(Mutator)), (selected, batch, batchRandom) =>
                selected is null ? batch : selected.Mutate(batch, batchRandom));
            if (refiner is not null)
            {
                offspring = refiner.Refine(offspring, random.Fork(nameof(Refiner)));
            }

            var offspringPopulation = offspring.ToEvaluated(evaluator.Evaluate(offspring, random.Fork(nameof(Evaluator))));
            var newPopulation = ElitismReplacer.Replace(oldPopulation, offspringPopulation, problem.Objective, populationSize, elites);
            return Population.From(newPopulation).ToPopulationState();
        }
    }
}

public static class GeneticAlgorithm
{
    /// <summary>
    /// Creates a genetic algorithm for a problem, asking the problem first and its search space second for every
    /// required operator the caller does not supply.
    /// </summary>
    /// <remarks>
    /// The creator, crossover and mutator are selected independently. An explicit argument wins, followed by a
    /// problem recommendation and then a search space recommendation. The selector, evaluator and elites come from
    /// <see cref="GeneticAlgorithmDefaults"/> when omitted. Other omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static GeneticAlgorithm<TCandidate> For<TProblem, TCandidate, TSearchSpace>(
        Problem<TProblem, TCandidate, TSearchSpace> problem,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = GeneticAlgorithmDefaults.PopulationSize,
        int? maximumGenerations = GeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = GeneticAlgorithmDefaults.MutationRate,
        CountOrFraction? elites = null,
        CountOrFraction? numberOfOffspring = null,
        ITrigger? reevaluation = null)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var searchSpace = problem.SearchSpace;
        var recommendations = new OperatorRecommendationResolution(problem, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        crossover = recommendations.GetOrRecommend(nameof(crossover), crossover);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(GeneticAlgorithm));

        return Create(creator!, crossover!, mutator!, selector, evaluator, refiner, terminator, interceptor,
            populationSize: populationSize,
            maximumGenerations: maximumGenerations,
            mutationRate: mutationRate,
            elites: elites,
            numberOfOffspring: numberOfOffspring,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates a genetic algorithm from a search space's operator recommendations alone, with no problem instance.
    /// </summary>
    /// <remarks>
    /// The result runs against any problem over that search space. Pass the problem instead when that problem's own
    /// recommendations should be consulted.
    /// <para>
    /// The creator, crossover and mutator are selected independently. An explicit argument wins over the search
    /// space recommendation. The selector, evaluator and elites come from <see cref="GeneticAlgorithmDefaults"/> when
    /// omitted. Other omitted operators remain null.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static GeneticAlgorithm<TCandidate> For<TCandidate>(
        ISearchSpace<TCandidate> searchSpace,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = GeneticAlgorithmDefaults.PopulationSize,
        int? maximumGenerations = GeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = GeneticAlgorithmDefaults.MutationRate,
        CountOrFraction? elites = null,
        CountOrFraction? numberOfOffspring = null,
        ITrigger? reevaluation = null)
    {
        var recommendations = new OperatorRecommendationResolution(problem: null, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        crossover = recommendations.GetOrRecommend(nameof(crossover), crossover);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(GeneticAlgorithm));

        return Create(creator!, crossover!, mutator!, selector, evaluator, refiner, terminator, interceptor,
            populationSize: populationSize,
            maximumGenerations: maximumGenerations,
            mutationRate: mutationRate,
            elites: elites,
            numberOfOffspring: numberOfOffspring,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates a genetic algorithm from the operators it requires, inferring the candidate type from them. Every
    /// remaining member is optional and falls back to <see cref="GeneticAlgorithmDefaults"/>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="For{TProblem, TCandidate, TSearchSpace}"/> instead when a problem or search space should supply
    /// the operators.
    /// </remarks>
    public static GeneticAlgorithm<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Crossover, TCandidate> crossover,
        IOperator<Mutation, TCandidate> mutator,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = GeneticAlgorithmDefaults.PopulationSize,
        int? maximumGenerations = GeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = GeneticAlgorithmDefaults.MutationRate,
        CountOrFraction? elites = null,
        CountOrFraction? numberOfOffspring = null,
        ITrigger? reevaluation = null)
    {
        return new()
        {
            Creator = creator,
            Crossover = crossover,
            Mutator = mutator,
            Selector = selector ?? GeneticAlgorithmDefaults.Selector<TCandidate>(),
            Evaluator = evaluator ?? GeneticAlgorithmDefaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
            Refiner = refiner,
            Terminator = terminator,
            Interceptor = interceptor,
            PopulationSize = populationSize,
            MaximumGenerations = maximumGenerations,
            MutationRate = mutationRate,
            Elites = elites ?? GeneticAlgorithmDefaults.Elites,
            NumberOfOffspring = numberOfOffspring
        };
    }
}
