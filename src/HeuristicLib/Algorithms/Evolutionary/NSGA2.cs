using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// Evolves a population towards the Pareto front of several objectives by nondominated sorting and crowding distance
/// (NSGA-II).
/// </summary>
/// <remarks>
/// Described by Deb, Pratap, Agarwal and Meyarivan (2002), A Fast and Elitist Multiobjective Genetic Algorithm: NSGA-II,
/// IEEE Transactions on Evolutionary Computation 6(2). The next population always comes from the previous one and the
/// offspring together, as <see cref="ParetoCrowdingReplacer{TCandidate}"/> chooses it.
/// </remarks>
#pragma warning disable S101
[Configuration("NSGA2")]
public record NSGA2<TCandidate>
#pragma warning restore S101
    : IterativeAlgorithm<NSGA2<TCandidate>, TCandidate, PopulationState<TCandidate>>
{
    /// <summary>The number of candidates in each population. The expected value is positive.</summary>
    /// <remarks>Validation rejects zero or less, which leaves no population to evolve.</remarks>
    public int PopulationSize { get; init; } = NSGA2Defaults.PopulationSize;

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.Creator"/>
    public required IOperator<Creation, TCandidate> Creator { get; init; }

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.Crossover"/>
    public required IOperator<Crossover, TCandidate> Crossover { get; init; }

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.Mutator"/>
    public required IOperator<Mutation, TCandidate> Mutator { get; init; }

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.Selector"/>
    public IOperator<Selection, TCandidate> Selector { get; init; } = NSGA2Defaults.Selector<TCandidate>();

    /// <summary>
    /// Whether, when the survivors are chosen, a candidate dominates later ones with the same objective vector, which keeps
    /// duplicates from filling the best front.
    /// </summary>
    /// <remarks>
    /// A <see cref="ParetoCrowdingTournamentSelector{TCandidate}"/> as <see cref="Selector"/>, also the default one, has the
    /// same option of its own, so set both when you construct the algorithm directly or change it using <c>with</c>.
    /// </remarks>
    public bool DominateOnEqualities { get; init; } = NSGA2Defaults.DominateOnEqualities;

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.Evaluator"/>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = NSGA2Defaults.Evaluator<TCandidate>();

    /// <summary>
    /// When due, reevaluate retained candidates before using them in this step. <see langword="null"/>
    /// disables reevaluation.
    /// </summary>
    public ITrigger? Reevaluation { get; init; }

    /// <summary>
    /// Gets the probability that an offspring is mutated. The expected value is in <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// The rate is applied as a threshold against a random value in <c>[0, 1)</c>. A value at most zero, negative
    /// infinity and <c>NaN</c> never mutate; a value at least one and positive infinity always mutate.
    /// </remarks>
    public double MutationRate { get; init; } = NSGA2Defaults.MutationRate;

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.Refiner"/>
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }
    /// <summary>
    /// Gets the generation limit, or <see langword="null"/> for no limit. The expected value is positive.
    /// </summary>
    /// <remarks>A nonpositive limit completes before the first generation is produced.</remarks>
    public int? MaximumGenerations { get; init; } = NSGA2Defaults.MaximumGenerations;

    public static Parameter<NSGA2<TCandidate>, int> PopulationSizeParameter { get; } =
        new(nameof(PopulationSize), static a2 => a2.PopulationSize, static (a2, value) => a2 with { PopulationSize = value });

    public static Parameter<NSGA2<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static a2 => a2.Creator, static (a2, value) => a2 with { Creator = value });

    public static Parameter<NSGA2<TCandidate>, IOperator<Crossover, TCandidate>> CrossoverParameter { get; } =
        new(nameof(Crossover), static a2 => a2.Crossover, static (a2, value) => a2 with { Crossover = value });

    public static Parameter<NSGA2<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static a2 => a2.Mutator, static (a2, value) => a2 with { Mutator = value });

    public static Parameter<NSGA2<TCandidate>, IOperator<Selection, TCandidate>> SelectorParameter { get; } =
        new(nameof(Selector), static a2 => a2.Selector, static (a2, value) => a2 with { Selector = value });

    public static Parameter<NSGA2<TCandidate>, bool> DominateOnEqualitiesParameter { get; } =
        new(nameof(DominateOnEqualities), static a2 => a2.DominateOnEqualities,
            static (a2, value) => a2 with { DominateOnEqualities = value });

    public static Parameter<NSGA2<TCandidate>, ITrigger?> ReevaluationParameter { get; } =
        new(nameof(Reevaluation), static algorithm => algorithm.Reevaluation, static (algorithm, value) => algorithm with { Reevaluation = value });

    public static Parameter<NSGA2<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static a2 => a2.Evaluator, static (a2, value) => a2 with { Evaluator = value });

    public static Parameter<NSGA2<TCandidate>, double> MutationRateParameter { get; } =
        new(nameof(MutationRate), static a2 => a2.MutationRate, static (a2, value) => a2 with { MutationRate = value });

    public static Parameter<NSGA2<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static a2 => a2.Refiner, static (a2, value) => a2 with { Refiner = value });

    public static Parameter<NSGA2<TCandidate>, int?> MaximumGenerationsParameter { get; } =
        new(nameof(MaximumGenerations), static a2 => a2.MaximumGenerations, static (a2, value) => a2 with { MaximumGenerations = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } =
    [
        PopulationSizeParameter, CreatorParameter, CrossoverParameter, MutatorParameter, SelectorParameter, DominateOnEqualitiesParameter,
        EvaluatorParameter, ReevaluationParameter, MutationRateParameter, RefinerParameter, MaximumGenerationsParameter
    ];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(PopulationSize > 0, PopulationSizeParameter, "must be positive");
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
        var refiner = scope.ResolveOptional(Refiner);
        return new Executor(interceptor, evaluator, reevaluation, creator, crossover, mutator, selector, refiner,
            PopulationSize, MaximumGenerations, MutationRate, DominateOnEqualities, scope.Problem.Objective);
    }

    private sealed class Executor(
        IInterceptionExecutor<PopulationState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ITriggerExecutor? reevaluation,
        ICreationExecutor<TCandidate> creator,
        ICrossoverExecutor<TCandidate> crossover,
        IMutationExecutor<TCandidate> mutator,
        ISelectionExecutor<TCandidate> selector,
        IRefinementExecutor<TCandidate>? refiner,
        int populationSize,
        int? maximumGenerations,
        double mutationRate,
        bool dominateOnEqualities,
        ObjectiveDirections objective)
        : IterativeAlgorithmExecutor<PopulationState<TCandidate>>(interceptor)
    {
        private readonly WeightedRouter<IMutationExecutor<TCandidate>?> mutationRouter = WeightedRouter.AtRate(mutator, mutationRate);

        protected override bool HasCompleted(int yieldedStateCount, PopulationState<TCandidate>? previousState) =>
            maximumGenerations is not null && yieldedStateCount >= maximumGenerations.Value;

        protected override PopulationState<TCandidate> ExecuteStep(PopulationState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            if (previousState is null)
            {
                var initialSolutions = creator.Create(populationSize, random.Fork(nameof(Creator)));
                if (refiner is not null)
                {
                    initialSolutions = refiner.Refine(initialSolutions, random.Fork(nameof(Refiner)));
                }

                var initialPopulation = initialSolutions.ToEvaluated(evaluator.Evaluate(initialSolutions, random.Fork(nameof(Evaluator))));
                return Population.From(initialPopulation).ToPopulationState();
            }

            IReadOnlyList<EvaluatedCandidate<TCandidate>> oldPopulation = previousState.Population.EvaluatedCandidates;
            if (reevaluation?.IsDue() == true)
            {
                var candidates = previousState.Population.Candidates;
                oldPopulation = candidates.ToEvaluated(evaluator.Evaluate(candidates, random.Fork(nameof(Reevaluation))));
            }

            var parents = selector.Select(oldPopulation, populationSize * 2, random.Fork(nameof(Selector))).ToParents();
            var children = crossover.Cross(parents, random.Fork(nameof(Crossover)));
            var mutants = mutationRouter.Route(children, random.Fork(nameof(Mutator)), (selected, batch, batchRandom) =>
                selected is null ? batch : selected.Mutate(batch, batchRandom));
            if (refiner is not null)
            {
                mutants = refiner.Refine(mutants, random.Fork(nameof(Refiner)));
            }

            var newPopulation = mutants.ToEvaluated(evaluator.Evaluate(mutants, random.Fork(nameof(Evaluator))));
            var nextPopulation = ParetoCrowdingReplacer.Replace(
                oldPopulation, newPopulation, objective, populationSize, dominateOnEqualities);

            return Population.From(nextPopulation).ToPopulationState();
        }
    }
}

#pragma warning disable S101
public static class NSGA2
#pragma warning restore S101
{
    /// <summary>
    /// Creates an NSGA-II for a problem, asking the problem first and its search space second for every required
    /// operator the caller does not supply.
    /// </summary>
    /// <remarks>
    /// The creator, crossover and mutator are selected independently. An explicit argument wins, followed by a
    /// problem recommendation and then a search space recommendation. The selector and evaluator come from
    /// <see cref="NSGA2Defaults"/> when omitted, and the default selector uses <paramref name="dominateOnEqualities"/> as
    /// well. Other omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static NSGA2<TCandidate> For<TProblem, TCandidate, TSearchSpace>(
        Problem<TProblem, TCandidate, TSearchSpace> problem,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = NSGA2Defaults.PopulationSize,
        int? maximumGenerations = NSGA2Defaults.MaximumGenerations,
        double mutationRate = NSGA2Defaults.MutationRate,
        ITrigger? reevaluation = null,
        bool dominateOnEqualities = NSGA2Defaults.DominateOnEqualities)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var searchSpace = problem.SearchSpace;
        var recommendations = new OperatorRecommendationResolution(problem, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        crossover = recommendations.GetOrRecommend(nameof(crossover), crossover);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(NSGA2));

        return Create(creator!, crossover!, mutator!, selector, evaluator, refiner, interceptor,
            populationSize: populationSize,
            maximumGenerations: maximumGenerations,
            mutationRate: mutationRate,
            reevaluation: reevaluation,
            dominateOnEqualities: dominateOnEqualities);
    }

    /// <summary>
    /// Creates an NSGA-II from a search space's operator recommendations alone, with no problem instance.
    /// </summary>
    /// <remarks>
    /// The creator, crossover and mutator are selected independently. An explicit argument wins over the search
    /// space recommendation. The selector and evaluator come from <see cref="NSGA2Defaults"/> when omitted, and the default
    /// selector uses <paramref name="dominateOnEqualities"/> as well. Other omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static NSGA2<TCandidate> For<TCandidate>(
        ISearchSpace<TCandidate> searchSpace,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = NSGA2Defaults.PopulationSize,
        int? maximumGenerations = NSGA2Defaults.MaximumGenerations,
        double mutationRate = NSGA2Defaults.MutationRate,
        ITrigger? reevaluation = null,
        bool dominateOnEqualities = NSGA2Defaults.DominateOnEqualities)
    {
        var recommendations = new OperatorRecommendationResolution(problem: null, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        crossover = recommendations.GetOrRecommend(nameof(crossover), crossover);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(NSGA2));

        return Create(creator!, crossover!, mutator!, selector, evaluator, refiner, interceptor,
            populationSize: populationSize,
            maximumGenerations: maximumGenerations,
            mutationRate: mutationRate,
            reevaluation: reevaluation,
            dominateOnEqualities: dominateOnEqualities);
    }

    /// <summary>
    /// Creates an NSGA-II from the operators it requires, inferring the candidate type from them. Every remaining
    /// member is optional and falls back to <see cref="NSGA2Defaults"/>.
    /// </summary>
    /// <remarks>The default selector uses <paramref name="dominateOnEqualities"/> as well.</remarks>
    public static NSGA2<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Crossover, TCandidate> crossover,
        IOperator<Mutation, TCandidate> mutator,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = NSGA2Defaults.PopulationSize,
        int? maximumGenerations = NSGA2Defaults.MaximumGenerations,
        double mutationRate = NSGA2Defaults.MutationRate,
        ITrigger? reevaluation = null,
        bool dominateOnEqualities = NSGA2Defaults.DominateOnEqualities)
    {
        return new()
        {
            Creator = creator,
            Crossover = crossover,
            Mutator = mutator,
            Selector = selector ?? NSGA2Defaults.Selector<TCandidate>(dominateOnEqualities),
            DominateOnEqualities = dominateOnEqualities,
            Evaluator = evaluator ?? NSGA2Defaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
            Refiner = refiner,
            Interceptor = interceptor,
            PopulationSize = populationSize,
            MaximumGenerations = maximumGenerations,
            MutationRate = mutationRate
        };
    }
}
