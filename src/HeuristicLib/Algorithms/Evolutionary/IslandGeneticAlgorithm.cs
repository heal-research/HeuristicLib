using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// A genetic algorithm with several populations, the islands. They evolve on their own and exchange some candidates at a
/// fixed interval, so that good candidates spread slowly and the islands stay different for longer.
/// </summary>
/// <remarks>
/// Every generation does the following:
/// <list type="number">
/// <item>Each island produces its next population like a <see cref="GeneticAlgorithm{TCandidate}"/>, from its own members
/// only.</item>
/// <item>In every generation whose number is a multiple of <see cref="MigrationInterval"/>, candidates migrate. The
/// <see cref="EmigrantSelector"/> first selects the emigrants of every island. Then each island receives the emigrants of
/// the islands that <see cref="Topology"/> names, and its <see cref="ImmigrantReplacer"/> chooses the members among
/// residents and immigrants. Emigrants are copied, so sending a candidate does not remove it from its island. It competes
/// with the immigrants there like every other resident.</item>
/// </list>
/// All islands share the operators. Every call works on the candidates of one island and has a random stream of its own.
/// Migration evaluates nothing. The terminator and the interceptor see the whole
/// <see cref="IslandState{TCandidate}"/> once per generation, after the migration.
/// <para>
/// Described as a distributed genetic algorithm by Tanese (1989), Distributed Genetic Algorithms, Proceedings of the Third
/// International Conference on Genetic Algorithms.
/// </para>
/// </remarks>
[Configuration("IslandGeneticAlgorithm")]
public record IslandGeneticAlgorithm<TCandidate>
    : IterativeAlgorithm<IslandGeneticAlgorithm<TCandidate>, TCandidate, IslandState<TCandidate>>
{
    /// <summary>Gets the number of islands. The expected value is at least two.</summary>
    /// <remarks>
    /// One island has no partner for migration and evolves like a <see cref="GeneticAlgorithm{TCandidate}"/>. Validation
    /// rejects zero or less. A run from a state with a different number of islands fails.
    /// </remarks>
    public int NumberOfIslands { get; init; } = IslandGeneticAlgorithmDefaults.NumberOfIslands;

    /// <summary>Gets the number of candidates on each island. The expected value is positive.</summary>
    /// <remarks>Validation rejects zero or less, which leaves no population to evolve.</remarks>
    public int IslandSize { get; init; } = IslandGeneticAlgorithmDefaults.IslandSize;

    /// <summary>Gets the number of generations between two migrations. The expected value is positive.</summary>
    /// <remarks>Values below one act as one. A value of at least <see cref="MaximumGenerations"/> keeps the islands apart in a new run.</remarks>
    public int MigrationInterval { get; init; } = IslandGeneticAlgorithmDefaults.MigrationInterval;

    /// <summary>
    /// Gets the candidates each island sends to every island it is a source of. An integer is an exact count, which is
    /// expected to be nonnegative and at most <see cref="IslandSize"/>. A fraction is a share of <see cref="IslandSize"/>,
    /// rounded up and expected in <c>[0, 1]</c>, so <c>0.15</c> sends fifteen percent.
    /// </summary>
    /// <remarks>
    /// <see cref="CountOrFraction.ToCount"/> describes the rounding, by which a positive share sends at least one candidate.
    /// A value at most zero and <c>NaN</c> send none, so no migration takes place. A larger value asks the
    /// <see cref="EmigrantSelector"/> for at most <see cref="IslandSize"/> candidates.
    /// </remarks>
    public CountOrFraction Migrants { get; init; } = IslandGeneticAlgorithmDefaults.Migrants;

    /// <summary>Gets the islands between which candidates migrate.</summary>
    public MigrationTopology Topology { get; init; } = IslandGeneticAlgorithmDefaults.Topology;

    /// <summary>Gets the creator of the initial population of every island.</summary>
    public required IOperator<Creation, TCandidate> Creator { get; init; }

    /// <summary>Gets the crossover that combines two selected parents of an island into each offspring.</summary>
    public required IOperator<Crossover, TCandidate> Crossover { get; init; }

    /// <summary>Gets the mutator of the offspring. Each is mutated with the probability <see cref="MutationRate"/>.</summary>
    public required IOperator<Mutation, TCandidate> Mutator { get; init; }

    /// <summary>Gets the selector of the parents on each island.</summary>
    public IOperator<Selection, TCandidate> Selector { get; init; } = IslandGeneticAlgorithmDefaults.Selector<TCandidate>();

    /// <summary>Gets the selector of the candidates that an island sends to other islands.</summary>
    public IOperator<Selection, TCandidate> EmigrantSelector { get; init; } = IslandGeneticAlgorithmDefaults.EmigrantSelector<TCandidate>();

    /// <summary>Gets the replacer that chooses the members of an island among its residents and the immigrants.</summary>
    /// <remarks>
    /// It receives the residents as the previous population, the immigrants from all sources as the offspring and
    /// <see cref="IslandSize"/> as the count. The default <see cref="PlusSelectionReplacer{TCandidate}"/> keeps the best of
    /// both. To let every immigrant replace one of the worst residents, also when it is worse itself, use an
    /// <see cref="ElitismReplacer{TCandidate}"/> whose elites are <see cref="IslandSize"/> minus the immigrants from all
    /// sources. With fewer elites, the island has fewer members until its next generation. With more, the worst
    /// of the elites and the immigrants find no place.
    /// </remarks>
    public IOperator<Replacement, TCandidate> ImmigrantReplacer { get; init; } = IslandGeneticAlgorithmDefaults.ImmigrantReplacer<TCandidate>();

    /// <summary>Gets the evaluator of the initial populations and the offspring, which also reevaluates retained populations.</summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = IslandGeneticAlgorithmDefaults.Evaluator<TCandidate>();

    /// <summary>When due, evaluate the retained population of every island once before selection. Null disables reevaluation.</summary>
    public ITrigger? Reevaluation { get; init; }

    /// <summary>
    /// Gets the best members each island keeps from its previous population. An integer is an exact count, which is expected
    /// to be nonnegative and below <see cref="IslandSize"/>. A fraction is a share of <see cref="IslandSize"/>, rounded up and
    /// expected in <c>[0, 1]</c>, so <c>0.05</c> keeps five percent.
    /// </summary>
    /// <remarks>
    /// <see cref="CountOrFraction.ToCount"/> describes the rounding, by which a positive share keeps at least one member. A
    /// value at most zero and <c>NaN</c> keep none. A larger value keeps at most <see cref="IslandSize"/> members. Each island
    /// creates one offspring for every place that its elites leave. If they take every place, one offspring is still created
    /// and competes with them. Immigrants can replace an elite.
    /// </remarks>
    public CountOrFraction Elites { get; init; } = IslandGeneticAlgorithmDefaults.Elites;

    /// <summary>
    /// Gets the refiner of the initial populations and the offspring, applied before their evaluation, or
    /// <see langword="null"/> for no refinement.
    /// </summary>
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }

    /// <summary>Gets the terminator that can end the run after any generation.</summary>
    /// <remarks>
    /// It sees the whole <see cref="IslandState{TCandidate}"/>. A terminator written for a population, such as
    /// <see cref="TargetTerminator{TCandidate}"/>, reads the candidates of all islands.
    /// </remarks>
    public IOperator<Termination, TCandidate>? Terminator { get; init; }

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.MaximumGenerations"/>
    public int? MaximumGenerations { get; init; } = IslandGeneticAlgorithmDefaults.MaximumGenerations;

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.MutationRate"/>
    public double MutationRate { get; init; } = IslandGeneticAlgorithmDefaults.MutationRate;

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, int> NumberOfIslandsParameter { get; } =
        new(nameof(NumberOfIslands), static algorithm => algorithm.NumberOfIslands, static (algorithm, value) => algorithm with { NumberOfIslands = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, int> IslandSizeParameter { get; } =
        new(nameof(IslandSize), static algorithm => algorithm.IslandSize, static (algorithm, value) => algorithm with { IslandSize = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, int> MigrationIntervalParameter { get; } =
        new(nameof(MigrationInterval), static algorithm => algorithm.MigrationInterval, static (algorithm, value) => algorithm with { MigrationInterval = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, CountOrFraction> MigrantsParameter { get; } =
        new(nameof(Migrants), static algorithm => algorithm.Migrants, static (algorithm, value) => algorithm with { Migrants = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, MigrationTopology> TopologyParameter { get; } =
        new(nameof(Topology), static algorithm => algorithm.Topology, static (algorithm, value) => algorithm with { Topology = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, IOperator<Crossover, TCandidate>> CrossoverParameter { get; } =
        new(nameof(Crossover), static algorithm => algorithm.Crossover, static (algorithm, value) => algorithm with { Crossover = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static algorithm => algorithm.Mutator, static (algorithm, value) => algorithm with { Mutator = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, IOperator<Selection, TCandidate>> SelectorParameter { get; } =
        new(nameof(Selector), static algorithm => algorithm.Selector, static (algorithm, value) => algorithm with { Selector = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, IOperator<Selection, TCandidate>> EmigrantSelectorParameter { get; } =
        new(nameof(EmigrantSelector), static algorithm => algorithm.EmigrantSelector, static (algorithm, value) => algorithm with { EmigrantSelector = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, IOperator<Replacement, TCandidate>> ImmigrantReplacerParameter { get; } =
        new(nameof(ImmigrantReplacer), static algorithm => algorithm.ImmigrantReplacer, static (algorithm, value) => algorithm with { ImmigrantReplacer = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, ITrigger?> ReevaluationParameter { get; } =
        new(nameof(Reevaluation), static algorithm => algorithm.Reevaluation, static (algorithm, value) => algorithm with { Reevaluation = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, CountOrFraction> ElitesParameter { get; } =
        new(nameof(Elites), static algorithm => algorithm.Elites, static (algorithm, value) => algorithm with { Elites = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static algorithm => algorithm.Refiner, static (algorithm, value) => algorithm with { Refiner = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, IOperator<Termination, TCandidate>?> TerminatorParameter { get; } =
        new(nameof(Terminator), static algorithm => algorithm.Terminator, static (algorithm, value) => algorithm with { Terminator = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, int?> MaximumGenerationsParameter { get; } =
        new(nameof(MaximumGenerations), static algorithm => algorithm.MaximumGenerations, static (algorithm, value) => algorithm with { MaximumGenerations = value });

    public static Parameter<IslandGeneticAlgorithm<TCandidate>, double> MutationRateParameter { get; } =
        new(nameof(MutationRate), static algorithm => algorithm.MutationRate, static (algorithm, value) => algorithm with { MutationRate = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [NumberOfIslandsParameter, IslandSizeParameter, MigrationIntervalParameter, MigrantsParameter, TopologyParameter, CreatorParameter, CrossoverParameter, MutatorParameter, SelectorParameter, EmigrantSelectorParameter, ImmigrantReplacerParameter, EvaluatorParameter, ReevaluationParameter, ElitesParameter, RefinerParameter, TerminatorParameter, MaximumGenerationsParameter, MutationRateParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(NumberOfIslands > 0, NumberOfIslandsParameter, "must be positive");
        context.Require(IslandSize > 0, IslandSizeParameter, "must be positive");
        if (Elites.ToCount(referenceCount: 1) > 0)
            context.RequireTotalOrder(ElitesParameter);

        var sources = Enumerable.Range(0, Math.Max(NumberOfIslands, 0)).SelectMany(island => Topology.GetSources(island, NumberOfIslands));
        context.Require(sources.All(source => source >= 0 && source < NumberOfIslands), TopologyParameter, "must name existing islands as sources");
    }

    protected override IterativeAlgorithmExecutor<IslandState<TCandidate>> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, IslandState<TCandidate>> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var reevaluation = Reevaluation is null ? null : scope.CreateChildScope().Resolve(Reevaluation);
        var creator = scope.Resolve(Creator);
        var crossover = scope.Resolve(Crossover);
        var mutator = scope.Resolve(Mutator);
        var selector = scope.Resolve(Selector);
        var emigrantSelector = scope.Resolve(EmigrantSelector);
        var immigrantReplacer = scope.Resolve(ImmigrantReplacer);
        var refiner = scope.ResolveOptional(Refiner);
        var terminator = scope.ResolveOptional(Terminator);
        return new Executor(interceptor, evaluator, reevaluation, creator, crossover, mutator, selector, emigrantSelector, immigrantReplacer, refiner, terminator,
            NumberOfIslands, IslandSize, Math.Max(MigrationInterval, 1), Math.Clamp(Migrants.ToCount(IslandSize), 0, IslandSize), Topology,
            Math.Clamp(Elites.ToCount(IslandSize), 0, IslandSize), MaximumGenerations, MutationRate, scope.Problem.Objective);
    }

    private sealed class Executor(
        IInterceptionExecutor<IslandState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ITriggerExecutor? reevaluation,
        ICreationExecutor<TCandidate> creator,
        ICrossoverExecutor<TCandidate> crossover,
        IMutationExecutor<TCandidate> mutator,
        ISelectionExecutor<TCandidate> selector,
        ISelectionExecutor<TCandidate> emigrantSelector,
        IReplacementExecutor<TCandidate> immigrantReplacer,
        IRefinementExecutor<TCandidate>? refiner,
        ITerminationExecutor<IslandState<TCandidate>>? terminator,
        int numberOfIslands,
        int islandSize,
        int migrationInterval,
        int migrants,
        MigrationTopology topology,
        int elites,
        int? maximumGenerations,
        double mutationRate,
        ObjectiveDirections objective)
        : IterativeAlgorithmExecutor<IslandState<TCandidate>>(interceptor)
    {
        private readonly WeightedRouter<IMutationExecutor<TCandidate>?> mutationRouter = WeightedRouter.AtRate(mutator, mutationRate);

        protected override bool HasCompleted(int yieldedStateCount, IslandState<TCandidate>? previousState)
        {
            return maximumGenerations is not null && yieldedStateCount >= maximumGenerations.Value;
        }

        protected override bool IsTerminalState(IslandState<TCandidate> state, int yieldedStateCount, IslandState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            return terminator?.IsTerminalState(state, random) == true;
        }

        protected override IslandState<TCandidate> ExecuteStep(IslandState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            var islands = new IReadOnlyList<EvaluatedCandidate<TCandidate>>[numberOfIslands];
            if (previousState is null)
            {
                for (var island = 0; island < islands.Length; island++)
                    islands[island] = Initialize(random.Fork(island));

                return CreateState(islands, generation: 0);
            }

            if (previousState.Islands.Count != numberOfIslands)
                throw new InvalidOperationException($"The state that {nameof(IslandGeneticAlgorithm)} continues from has {previousState.Islands.Count} islands, but its {nameof(NumberOfIslands)} is {numberOfIslands}.");

            var generation = checked(previousState.Generation + 1);
            var reevaluates = reevaluation?.IsDue() == true;
            for (var island = 0; island < islands.Length; island++)
                islands[island] = Reproduce(previousState.Islands[island], reevaluates, random.Fork(island));

            if (migrants > 0 && generation % migrationInterval == 0)
                islands = Migrate(islands, random.Fork(nameof(Migrate)));

            return CreateState(islands, generation);
        }

        private static IslandState<TCandidate> CreateState(IReadOnlyList<EvaluatedCandidate<TCandidate>>[] islands, int generation)
        {
            return new() { Islands = [.. islands.Select(members => Population.From(members))], Generation = generation };
        }

        private IReadOnlyList<EvaluatedCandidate<TCandidate>> Initialize(IRandomNumberGenerator random)
        {
            return RefineAndEvaluate(creator.Create(islandSize, random.Fork(nameof(Creator))), random);
        }

        private IReadOnlyList<EvaluatedCandidate<TCandidate>> Reproduce(Population<TCandidate> population, bool reevaluates, IRandomNumberGenerator random)
        {
            IReadOnlyList<EvaluatedCandidate<TCandidate>> members = population.EvaluatedCandidates;
            if (reevaluates)
            {
                var candidates = population.Candidates;
                members = candidates.ToEvaluated(evaluator.Evaluate(candidates, random.Fork(nameof(Reevaluation))));
            }

            var offspringCount = Math.Max(islandSize - Math.Min(elites, members.Count), 1);
            var parents = selector.Select(members, offspringCount * 2, random.Fork(nameof(Selector)));
            var offspring = crossover.Cross(parents.ToParents(), random.Fork(nameof(Crossover)));
            offspring = mutationRouter.Route(offspring, random.Fork(nameof(Mutator)), (selected, batch, batchRandom) =>
                selected is null ? batch : selected.Mutate(batch, batchRandom));
            return ElitismReplacer.Replace(members, RefineAndEvaluate(offspring, random), objective, islandSize, elites);
        }

        private IReadOnlyList<EvaluatedCandidate<TCandidate>> RefineAndEvaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            if (refiner is not null)
                candidates = refiner.Refine(candidates, random.Fork(nameof(Refiner)));

            return candidates.ToEvaluated(evaluator.Evaluate(candidates, random.Fork(nameof(Evaluator))));
        }

        // Every island selects its emigrants before any island changes, so the order of the islands does not matter and no
        // candidate moves on in the migration that brought it.
        private IReadOnlyList<EvaluatedCandidate<TCandidate>>[] Migrate(IReadOnlyList<EvaluatedCandidate<TCandidate>>[] islands, IRandomNumberGenerator random)
        {
            var emigrants = new IReadOnlyList<EvaluatedCandidate<TCandidate>>[islands.Length];
            for (var island = 0; island < islands.Length; island++)
                emigrants[island] = emigrantSelector.Select(islands[island], migrants, random.Fork(island).Fork(nameof(EmigrantSelector)));

            var settled = new IReadOnlyList<EvaluatedCandidate<TCandidate>>[islands.Length];
            for (var island = 0; island < islands.Length; island++)
            {
                var immigrants = topology.GetSources(island, islands.Length).SelectMany(source => emigrants[source]).ToArray();
                settled[island] = immigrants.Length == 0
                    ? islands[island]
                    : immigrantReplacer.Replace(islands[island], immigrants, islandSize, random.Fork(island).Fork(nameof(ImmigrantReplacer)));
            }

            return settled;
        }
    }
}

public static class IslandGeneticAlgorithm
{
    /// <summary>
    /// Creates an island genetic algorithm for a problem, asking the problem first and its search space second for every
    /// required operator the caller does not supply.
    /// </summary>
    /// <remarks>
    /// The creator, crossover and mutator are selected independently. An explicit argument wins, followed by a
    /// problem recommendation and then a search space recommendation. The other operators, the migrants, the topology and the
    /// elites come from <see cref="IslandGeneticAlgorithmDefaults"/> when omitted. An omitted refiner, terminator,
    /// interceptor or reevaluation remains null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static IslandGeneticAlgorithm<TCandidate> For<TProblem, TCandidate, TSearchSpace>(
        Problem<TProblem, TCandidate, TSearchSpace> problem,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<IslandState<TCandidate>>, TCandidate>? interceptor = null,
        int numberOfIslands = IslandGeneticAlgorithmDefaults.NumberOfIslands,
        int islandSize = IslandGeneticAlgorithmDefaults.IslandSize,
        int migrationInterval = IslandGeneticAlgorithmDefaults.MigrationInterval,
        CountOrFraction? migrants = null,
        MigrationTopology? topology = null,
        IOperator<Selection, TCandidate>? emigrantSelector = null,
        IOperator<Replacement, TCandidate>? immigrantReplacer = null,
        int? maximumGenerations = IslandGeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = IslandGeneticAlgorithmDefaults.MutationRate,
        CountOrFraction? elites = null,
        ITrigger? reevaluation = null)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var recommendations = new OperatorRecommendationResolution(problem, problem.SearchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        crossover = recommendations.GetOrRecommend(nameof(crossover), crossover);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(IslandGeneticAlgorithm));

        return Create(creator!, crossover!, mutator!, selector, evaluator, refiner, terminator, interceptor,
            numberOfIslands: numberOfIslands,
            islandSize: islandSize,
            migrationInterval: migrationInterval,
            migrants: migrants,
            topology: topology,
            emigrantSelector: emigrantSelector,
            immigrantReplacer: immigrantReplacer,
            maximumGenerations: maximumGenerations,
            mutationRate: mutationRate,
            elites: elites,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates an island genetic algorithm from a search space's operator recommendations alone, with no problem instance.
    /// </summary>
    /// <remarks>
    /// The result runs against any problem over that search space. Pass the problem instead when that problem's own
    /// recommendations should be consulted.
    /// <para>
    /// The creator, crossover and mutator are selected independently. An explicit argument wins over the search
    /// space recommendation. The other operators, the migrants, the topology and the elites come from
    /// <see cref="IslandGeneticAlgorithmDefaults"/> when omitted. An omitted refiner, terminator, interceptor or
    /// reevaluation remains null.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static IslandGeneticAlgorithm<TCandidate> For<TCandidate>(
        ISearchSpace<TCandidate> searchSpace,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<IslandState<TCandidate>>, TCandidate>? interceptor = null,
        int numberOfIslands = IslandGeneticAlgorithmDefaults.NumberOfIslands,
        int islandSize = IslandGeneticAlgorithmDefaults.IslandSize,
        int migrationInterval = IslandGeneticAlgorithmDefaults.MigrationInterval,
        CountOrFraction? migrants = null,
        MigrationTopology? topology = null,
        IOperator<Selection, TCandidate>? emigrantSelector = null,
        IOperator<Replacement, TCandidate>? immigrantReplacer = null,
        int? maximumGenerations = IslandGeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = IslandGeneticAlgorithmDefaults.MutationRate,
        CountOrFraction? elites = null,
        ITrigger? reevaluation = null)
    {
        var recommendations = new OperatorRecommendationResolution(problem: null, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        crossover = recommendations.GetOrRecommend(nameof(crossover), crossover);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(IslandGeneticAlgorithm));

        return Create(creator!, crossover!, mutator!, selector, evaluator, refiner, terminator, interceptor,
            numberOfIslands: numberOfIslands,
            islandSize: islandSize,
            migrationInterval: migrationInterval,
            migrants: migrants,
            topology: topology,
            emigrantSelector: emigrantSelector,
            immigrantReplacer: immigrantReplacer,
            maximumGenerations: maximumGenerations,
            mutationRate: mutationRate,
            elites: elites,
            reevaluation: reevaluation);
    }

    /// <summary>
    /// Creates an island genetic algorithm from the operators it requires, inferring the candidate type from them. Every
    /// remaining member is optional and falls back to <see cref="IslandGeneticAlgorithmDefaults"/>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="For{TProblem, TCandidate, TSearchSpace}"/> instead when a problem or search space should supply
    /// the operators.
    /// </remarks>
    public static IslandGeneticAlgorithm<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Crossover, TCandidate> crossover,
        IOperator<Mutation, TCandidate> mutator,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<IslandState<TCandidate>>, TCandidate>? interceptor = null,
        int numberOfIslands = IslandGeneticAlgorithmDefaults.NumberOfIslands,
        int islandSize = IslandGeneticAlgorithmDefaults.IslandSize,
        int migrationInterval = IslandGeneticAlgorithmDefaults.MigrationInterval,
        CountOrFraction? migrants = null,
        MigrationTopology? topology = null,
        IOperator<Selection, TCandidate>? emigrantSelector = null,
        IOperator<Replacement, TCandidate>? immigrantReplacer = null,
        int? maximumGenerations = IslandGeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = IslandGeneticAlgorithmDefaults.MutationRate,
        CountOrFraction? elites = null,
        ITrigger? reevaluation = null)
    {
        return new()
        {
            Creator = creator,
            Crossover = crossover,
            Mutator = mutator,
            Selector = selector ?? IslandGeneticAlgorithmDefaults.Selector<TCandidate>(),
            Evaluator = evaluator ?? IslandGeneticAlgorithmDefaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
            Refiner = refiner,
            Terminator = terminator,
            Interceptor = interceptor,
            NumberOfIslands = numberOfIslands,
            IslandSize = islandSize,
            MigrationInterval = migrationInterval,
            Migrants = migrants ?? IslandGeneticAlgorithmDefaults.Migrants,
            Topology = topology ?? IslandGeneticAlgorithmDefaults.Topology,
            EmigrantSelector = emigrantSelector ?? IslandGeneticAlgorithmDefaults.EmigrantSelector<TCandidate>(),
            ImmigrantReplacer = immigrantReplacer ?? IslandGeneticAlgorithmDefaults.ImmigrantReplacer<TCandidate>(),
            MaximumGenerations = maximumGenerations,
            MutationRate = mutationRate,
            Elites = elites ?? IslandGeneticAlgorithmDefaults.Elites
        };
    }
}
