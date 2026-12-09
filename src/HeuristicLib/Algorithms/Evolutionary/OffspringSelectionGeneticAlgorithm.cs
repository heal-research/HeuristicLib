using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// A genetic algorithm that creates offspring in batches until enough of them are better than their own parents.
/// </summary>
/// <remarks>
/// Described as offspring selection by Affenzeller and Wagner (2005), Offspring Selection: A New Self-Adaptive Selection
/// Scheme for Genetic Algorithms, Adaptive and Natural Computing Algorithms, Springer. The places left for unsuccessful
/// offspring go to the first ones created, and a generation that reaches <see cref="MaximumSelectionPressure"/> is filled
/// with the next ones created, as in HeuristicLab. Unlike there, the default comparison factor is fixed at one instead of
/// rising from zero to one.
/// <para>
/// The problem must have a single objective. A <c>NaN</c> quality counts as infinitely bad, so an offspring that has it
/// never succeeds and every finite quality beats it.
/// </para>
/// </remarks>
public record OffspringSelectionGeneticAlgorithm<TCandidate>
    : IterativeAlgorithm<OffspringSelectionGeneticAlgorithm<TCandidate>, TCandidate, OffspringSelectionState<TCandidate>>
{
    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.PopulationSize"/>
    public int PopulationSize { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.PopulationSize;
    public required IOperator<Creation, TCandidate> Creator { get; init; }
    public required IOperator<Crossover, TCandidate> Crossover { get; init; }
    public required IOperator<Mutation, TCandidate> Mutator { get; init; }
    public IOperator<Termination, TCandidate>? Terminator { get; init; }
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.Evaluator<TCandidate>();
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.MaximumGenerations"/>
    public int? MaximumGenerations { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.MaximumGenerations;

    /// <summary>
    /// Gets the number of candidates of the previous population that replace the worst offspring. The expected value is
    /// nonnegative and below <see cref="PopulationSize"/>.
    /// </summary>
    /// <remarks>
    /// Elites replace offspring after the generation is complete, so they lower neither the required successes nor the
    /// selection pressure. A nonpositive value keeps none. A value of at least <see cref="PopulationSize"/> keeps the whole
    /// previous population.
    /// </remarks>
    public int Elites { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.Elites;

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.MutationRate"/>
    public double MutationRate { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.MutationRate;

    public IOperator<Selection, TCandidate> Selector { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.Selector<TCandidate>();

    /// <summary>
    /// Gets the share of the population that successful offspring have to fill, rounded up to whole candidates. The
    /// expected value is in <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>A value below zero and <c>NaN</c> require no successes. A value above one acts as one.</remarks>
    public double SuccessRatio { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.SuccessRatio;

    /// <summary>Gets the factor that places the quality an offspring has to beat between the qualities of its parents.</summary>
    public ComparisonFactor ComparisonFactor { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.ComparisonFactor;

    /// <summary>
    /// Gets the selection pressure from which a generation accepts every further offspring. The run ends after that
    /// generation. The expected value is above one.
    /// </summary>
    /// <remarks>
    /// The selection pressure is the number of offspring compared so far per population member. Filling the remaining
    /// places raises it above this value by at most about one. A nonpositive value and <c>NaN</c> accept every offspring
    /// from the start. With positive infinity, a generation continues until it has enough successes, even if there are
    /// none to find.
    /// </remarks>
    public double MaximumSelectionPressure { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.MaximumSelectionPressure;

    /// <summary>Gets the number of offspring created and evaluated together. The expected value is positive.</summary>
    /// <remarks>
    /// Every batch is evaluated completely, so a batch larger than <see cref="PopulationSize"/> always evaluates offspring
    /// the population has no place for. They do not count towards the selection pressure. Sizes below one act as one.
    /// </remarks>
    public int OffspringBatchSize { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.OffspringBatchSize;

    /// <summary>Gets whether offspring are compared with their parents before mutation instead of after it.</summary>
    /// <remarks>
    /// Every offspring is then refined and evaluated right after crossover for the comparison. An offspring that is
    /// mutated afterwards is refined and evaluated a second time, so a run needs about <see cref="MutationRate"/> times
    /// more refinements and evaluations per offspring. The population receives the mutated offspring with its new
    /// quality, but whether it succeeded was decided before mutation.
    /// </remarks>
    public bool CompareBeforeMutation { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.CompareBeforeMutation;

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, int> PopulationSizeParameter { get; } =
        new(nameof(PopulationSize), static algorithm => algorithm.PopulationSize, static (algorithm, value) => algorithm with { PopulationSize = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, IOperator<Crossover, TCandidate>> CrossoverParameter { get; } =
        new(nameof(Crossover), static algorithm => algorithm.Crossover, static (algorithm, value) => algorithm with { Crossover = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static algorithm => algorithm.Mutator, static (algorithm, value) => algorithm with { Mutator = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, IOperator<Termination, TCandidate>?> TerminatorParameter { get; } =
        new(nameof(Terminator), static algorithm => algorithm.Terminator, static (algorithm, value) => algorithm with { Terminator = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static algorithm => algorithm.Refiner, static (algorithm, value) => algorithm with { Refiner = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, int?> MaximumGenerationsParameter { get; } =
        new(nameof(MaximumGenerations), static algorithm => algorithm.MaximumGenerations, static (algorithm, value) => algorithm with { MaximumGenerations = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, int> ElitesParameter { get; } =
        new(nameof(Elites), static algorithm => algorithm.Elites, static (algorithm, value) => algorithm with { Elites = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, double> MutationRateParameter { get; } =
        new(nameof(MutationRate), static algorithm => algorithm.MutationRate, static (algorithm, value) => algorithm with { MutationRate = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, IOperator<Selection, TCandidate>> SelectorParameter { get; } =
        new(nameof(Selector), static algorithm => algorithm.Selector, static (algorithm, value) => algorithm with { Selector = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, double> SuccessRatioParameter { get; } =
        new(nameof(SuccessRatio), static algorithm => algorithm.SuccessRatio, static (algorithm, value) => algorithm with { SuccessRatio = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, ComparisonFactor> ComparisonFactorParameter { get; } =
        new(nameof(ComparisonFactor), static algorithm => algorithm.ComparisonFactor, static (algorithm, value) => algorithm with { ComparisonFactor = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, double> MaximumSelectionPressureParameter { get; } =
        new(nameof(MaximumSelectionPressure), static algorithm => algorithm.MaximumSelectionPressure, static (algorithm, value) => algorithm with { MaximumSelectionPressure = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, int> OffspringBatchSizeParameter { get; } =
        new(nameof(OffspringBatchSize), static algorithm => algorithm.OffspringBatchSize, static (algorithm, value) => algorithm with { OffspringBatchSize = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, bool> CompareBeforeMutationParameter { get; } =
        new(nameof(CompareBeforeMutation), static algorithm => algorithm.CompareBeforeMutation, static (algorithm, value) => algorithm with { CompareBeforeMutation = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PopulationSizeParameter, CreatorParameter, CrossoverParameter, MutatorParameter, TerminatorParameter, EvaluatorParameter, RefinerParameter, MaximumGenerationsParameter, ElitesParameter, MutationRateParameter, SelectorParameter, SuccessRatioParameter, ComparisonFactorParameter, MaximumSelectionPressureParameter, OffspringBatchSizeParameter, CompareBeforeMutationParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireSingleObjective();
        context.Require(PopulationSize > 0, PopulationSizeParameter, "must be positive");
        context.Require(MaximumGenerations is not null || !ComparisonFactor.RequiresGenerationLimit, ComparisonFactorParameter,
            $"needs a generation limit, and {nameof(MaximumGenerations)} is null");
    }

    protected override IterativeAlgorithmExecutor<OffspringSelectionState<TCandidate>> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, OffspringSelectionState<TCandidate>> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var creator = scope.Resolve(Creator);
        var crossover = scope.Resolve(Crossover);
        var mutator = scope.Resolve(Mutator);
        var selector = scope.Resolve(Selector);
        var terminator = scope.ResolveOptional(Terminator);
        var refiner = scope.ResolveOptional(Refiner);

        // The comparison is false for NaN, which then requires no successes.
        var requiredSuccesses = SuccessRatio > 0 ? (int)Math.Ceiling(Math.Min(SuccessRatio, 1) * PopulationSize) : 0;
        return new Executor(interceptor, evaluator, creator, crossover, mutator, selector, terminator, refiner,
            PopulationSize, MaximumGenerations, Elites, MutationRate, requiredSuccesses, ComparisonFactor, MaximumSelectionPressure * PopulationSize,
            Math.Max(OffspringBatchSize, 1), CompareBeforeMutation, scope.Problem.Objective.Directions[0]);
    }

    private sealed class Executor(
        IInterceptionExecutor<OffspringSelectionState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ICreationExecutor<TCandidate> creator,
        ICrossoverExecutor<TCandidate> crossover,
        IMutationExecutor<TCandidate> mutator,
        ISelectionExecutor<TCandidate> selector,
        ITerminationExecutor<OffspringSelectionState<TCandidate>>? terminator,
        IRefinementExecutor<TCandidate>? refiner,
        int populationSize,
        int? maximumGenerations,
        int elites,
        double mutationRate,
        int requiredSuccesses,
        ComparisonFactor comparisonFactor,
        double attemptLimit,
        int batchSize,
        bool compareBeforeMutation,
        ObjectiveDirection direction)
        : IterativeAlgorithmExecutor<OffspringSelectionState<TCandidate>>(interceptor)
    {
        private readonly WeightedRouter<IMutationExecutor<TCandidate>?> mutationRouter = WeightedRouter.AtRate(mutator, mutationRate);

        protected override bool HasCompleted(int yieldedStateCount, OffspringSelectionState<TCandidate>? previousState) =>
            maximumGenerations is not null && yieldedStateCount >= maximumGenerations.Value;

        protected override bool IsTerminalState(OffspringSelectionState<TCandidate> state, int yieldedStateCount, OffspringSelectionState<TCandidate>? previousState, IRandomNumberGenerator random) =>
            state.SelectionPressureLimitReached || terminator?.IsTerminalState(state, random) == true;

        protected override OffspringSelectionState<TCandidate> ExecuteStep(OffspringSelectionState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            if (previousState is null)
            {
                var initialSolutions = creator.Create(populationSize, random.Fork(nameof(Creator)));
                if (refiner is not null)
                {
                    initialSolutions = refiner.Refine(initialSolutions, random.Fork(nameof(Refiner)));
                }

                var initialObjectiveVectors = evaluator.Evaluate(initialSolutions, random.Fork(nameof(Evaluator)));
                return new()
                {
                    Population = Population.From(initialSolutions.ToEvaluated(initialObjectiveVectors)),
                    ComparisonFactor = GetFactor(generation: 0)
                };
            }

            var oldPopulation = previousState.Population.EvaluatedCandidates;
            var factor = GetFactor(previousState.Generation);
            var accepted = new List<EvaluatedCandidate<TCandidate>>(populationSize);
            var unsuccessfulPlaces = populationSize - requiredSuccesses;
            var attempts = 0;
            var successes = 0;
            var batch = 0;
            while (accepted.Count < populationSize)
            {
                // Every batch calls the same operators, so its index keeps it from repeating the offspring of the first.
                var batchRandom = random.Fork(batch++);
                var parents = selector.Select(oldPopulation, batchSize * 2, batchRandom.Fork(nameof(Selector)));
                var offspring = crossover.Cross(parents.ToParents(), batchRandom.Fork(nameof(Crossover)));
                IReadOnlyList<EvaluatedCandidate<TCandidate>> compared;
                IReadOnlyList<EvaluatedCandidate<TCandidate>> evaluatedOffspring;
                if (compareBeforeMutation)
                {
                    compared = RefineAndEvaluate(offspring, batchRandom);

                    // Only the mutated offspring change, so only they are refined and evaluated again.
                    evaluatedOffspring = mutationRouter.Route(compared, batchRandom.Fork(nameof(Mutator)), (selected, routed, routedRandom) =>
                        selected is null ? routed : RefineAndEvaluate(selected.Mutate([.. routed.Select(x => x.Candidate)], routedRandom), batchRandom.Fork("Mutated")));
                }
                else
                {
                    offspring = mutationRouter.Route(offspring, batchRandom.Fork(nameof(Mutator)), (selected, routed, routedRandom) =>
                        selected is null ? routed : selected.Mutate(routed, routedRandom));
                    compared = evaluatedOffspring = RefineAndEvaluate(offspring, batchRandom);
                }

                for (var i = 0; i < batchSize && accepted.Count < populationSize; i++)
                {
                    if (IsSuccessful(compared[i], parents[2 * i], parents[(2 * i) + 1], factor))
                    {
                        accepted.Add(evaluatedOffspring[i]);
                        successes++;
                    }
                    else if (unsuccessfulPlaces > 0 || IsLimitReached(attempts))
                    {
                        accepted.Add(evaluatedOffspring[i]);
                        unsuccessfulPlaces--;
                    }

                    attempts++;
                }
            }

            return new()
            {
                Population = Population.From(ReplaceWorstByElites(oldPopulation, accepted)),
                Generation = previousState.Generation + 1,
                ComparisonFactor = factor,
                AttemptedOffspring = attempts,
                SuccessfulOffspring = successes,
                SelectionPressureLimitReached = IsLimitReached(attempts)
            };
        }

        private IReadOnlyList<EvaluatedCandidate<TCandidate>> RefineAndEvaluate(IReadOnlyList<TCandidate> offspring, IRandomNumberGenerator random)
        {
            if (refiner is not null)
            {
                offspring = refiner.Refine(offspring, random.Fork(nameof(Refiner)));
            }

            return offspring.ToEvaluated(evaluator.Evaluate(offspring, random.Fork(nameof(Evaluator))));
        }

        // The generation limit counts the initial population, which no offspring are compared for.
        private double GetFactor(int generation) => comparisonFactor.GetValue(generation, maximumGenerations - 1);

        // A NaN limit is always reached, because it would otherwise never end a generation.
        private bool IsLimitReached(int attempts) => double.IsNaN(attemptLimit) || attempts >= attemptLimit;

        private bool IsSuccessful(EvaluatedCandidate<TCandidate> offspring, EvaluatedCandidate<TCandidate> parent1, EvaluatedCandidate<TCandidate> parent2, double factor)
        {
            var worse = Math.Max(GetCost(parent1), GetCost(parent2));
            var better = Math.Min(GetCost(parent1), GetCost(parent2));

            // Interpolation can round above equal costs, which would let a copy of the parents succeed, and an infinite cost
            // makes it NaN at the other parent's end.
            var threshold = factor switch
            {
                _ when worse.Equals(better) => better,
                0 => worse,
                1 => better,
                _ => double.Lerp(worse, better, factor)
            };
            return GetCost(offspring) < threshold;
        }

        // ElitismReplacer keeps the first offspring instead of the best ones.
        private IReadOnlyList<EvaluatedCandidate<TCandidate>> ReplaceWorstByElites(IReadOnlyList<EvaluatedCandidate<TCandidate>> oldPopulation, IReadOnlyList<EvaluatedCandidate<TCandidate>> offspring)
        {
            var eliteCount = Math.Clamp(elites, 0, Math.Min(oldPopulation.Count, populationSize));
            if (eliteCount == 0)
                return offspring;

            var remaining = offspring.Index().OrderByDescending(x => GetCost(x.Item)).Skip(eliteCount).OrderBy(x => x.Index).Select(x => x.Item);
            return [.. oldPopulation.OrderBy(GetCost).Take(eliteCount), .. remaining];
        }

        // The quality as a value to minimize, with NaN as the worst.
        private double GetCost(EvaluatedCandidate<TCandidate> candidate)
        {
            var quality = candidate.ObjectiveVector[0];
            if (double.IsNaN(quality))
                return double.PositiveInfinity;

            return direction == ObjectiveDirection.Maximize ? -quality : quality;
        }
    }
}

public static class OffspringSelectionGeneticAlgorithm
{
    /// <summary>
    /// Creates an offspring selection genetic algorithm for a problem, asking the problem first and its search space second for every
    /// required operator the caller does not supply.
    /// </summary>
    /// <remarks>
    /// The creator, crossover and mutator are selected independently. An explicit argument wins, followed by a
    /// problem recommendation and then a search space recommendation. The selector and evaluator come from
    /// <see cref="OffspringSelectionGeneticAlgorithmDefaults"/> when omitted. Other omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static OffspringSelectionGeneticAlgorithm<TCandidate> For<TProblem, TCandidate, TSearchSpace>(
        Problem<TProblem, TCandidate, TSearchSpace> problem,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<OffspringSelectionState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = OffspringSelectionGeneticAlgorithmDefaults.PopulationSize,
        int? maximumGenerations = OffspringSelectionGeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = OffspringSelectionGeneticAlgorithmDefaults.MutationRate,
        int elites = OffspringSelectionGeneticAlgorithmDefaults.Elites,
        double successRatio = OffspringSelectionGeneticAlgorithmDefaults.SuccessRatio,
        ComparisonFactor? comparisonFactor = null,
        double maximumSelectionPressure = OffspringSelectionGeneticAlgorithmDefaults.MaximumSelectionPressure,
        int offspringBatchSize = OffspringSelectionGeneticAlgorithmDefaults.OffspringBatchSize,
        bool compareBeforeMutation = OffspringSelectionGeneticAlgorithmDefaults.CompareBeforeMutation)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var searchSpace = problem.SearchSpace;
        var recommendations = new OperatorRecommendationResolution(problem, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        crossover = recommendations.GetOrRecommend(nameof(crossover), crossover);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(OffspringSelectionGeneticAlgorithm));

        return new()
        {
            Creator = creator!,
            Crossover = crossover!,
            Mutator = mutator!,
            Selector = selector ?? OffspringSelectionGeneticAlgorithmDefaults.Selector<TCandidate>(),
            Evaluator = evaluator ?? OffspringSelectionGeneticAlgorithmDefaults.Evaluator<TCandidate>(),
            Refiner = refiner,
            Terminator = terminator,
            Interceptor = interceptor,
            PopulationSize = populationSize,
            MaximumGenerations = maximumGenerations,
            MutationRate = mutationRate,
            Elites = elites,
            SuccessRatio = successRatio,
            ComparisonFactor = comparisonFactor ?? OffspringSelectionGeneticAlgorithmDefaults.ComparisonFactor,
            MaximumSelectionPressure = maximumSelectionPressure,
            OffspringBatchSize = offspringBatchSize,
            CompareBeforeMutation = compareBeforeMutation
        };
    }

    /// <summary>
    /// Creates an offspring selection genetic algorithm from a search space's operator recommendations alone, with no problem instance.
    /// </summary>
    /// <remarks>
    /// The result runs against any problem over that search space. Pass the problem instead when that problem's own
    /// recommendations should be consulted.
    /// <para>
    /// The creator, crossover and mutator are selected independently. An explicit argument wins over the search
    /// space recommendation. The selector and evaluator come from <see cref="OffspringSelectionGeneticAlgorithmDefaults"/> when
    /// omitted. Other omitted operators remain null.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static OffspringSelectionGeneticAlgorithm<TCandidate> For<TCandidate>(
        ISearchSpace<TCandidate> searchSpace,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<OffspringSelectionState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = OffspringSelectionGeneticAlgorithmDefaults.PopulationSize,
        int? maximumGenerations = OffspringSelectionGeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = OffspringSelectionGeneticAlgorithmDefaults.MutationRate,
        int elites = OffspringSelectionGeneticAlgorithmDefaults.Elites,
        double successRatio = OffspringSelectionGeneticAlgorithmDefaults.SuccessRatio,
        ComparisonFactor? comparisonFactor = null,
        double maximumSelectionPressure = OffspringSelectionGeneticAlgorithmDefaults.MaximumSelectionPressure,
        int offspringBatchSize = OffspringSelectionGeneticAlgorithmDefaults.OffspringBatchSize,
        bool compareBeforeMutation = OffspringSelectionGeneticAlgorithmDefaults.CompareBeforeMutation)
    {
        var recommendations = new OperatorRecommendationResolution(problem: null, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        crossover = recommendations.GetOrRecommend(nameof(crossover), crossover);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(OffspringSelectionGeneticAlgorithm));

        return new()
        {
            Creator = creator!,
            Crossover = crossover!,
            Mutator = mutator!,
            Selector = selector ?? OffspringSelectionGeneticAlgorithmDefaults.Selector<TCandidate>(),
            Evaluator = evaluator ?? OffspringSelectionGeneticAlgorithmDefaults.Evaluator<TCandidate>(),
            Refiner = refiner,
            Terminator = terminator,
            Interceptor = interceptor,
            PopulationSize = populationSize,
            MaximumGenerations = maximumGenerations,
            MutationRate = mutationRate,
            Elites = elites,
            SuccessRatio = successRatio,
            ComparisonFactor = comparisonFactor ?? OffspringSelectionGeneticAlgorithmDefaults.ComparisonFactor,
            MaximumSelectionPressure = maximumSelectionPressure,
            OffspringBatchSize = offspringBatchSize,
            CompareBeforeMutation = compareBeforeMutation
        };
    }

    /// <summary>
    /// Creates an offspring selection genetic algorithm from the operators it requires, inferring the candidate type from them. Every
    /// remaining member is optional and falls back to <see cref="OffspringSelectionGeneticAlgorithmDefaults"/>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="For{TProblem, TCandidate, TSearchSpace}"/> instead when a problem or search space should supply
    /// the operators.
    /// </remarks>
    public static OffspringSelectionGeneticAlgorithm<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Crossover, TCandidate> crossover,
        IOperator<Mutation, TCandidate> mutator,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<OffspringSelectionState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = OffspringSelectionGeneticAlgorithmDefaults.PopulationSize,
        int? maximumGenerations = OffspringSelectionGeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = OffspringSelectionGeneticAlgorithmDefaults.MutationRate,
        int elites = OffspringSelectionGeneticAlgorithmDefaults.Elites,
        double successRatio = OffspringSelectionGeneticAlgorithmDefaults.SuccessRatio,
        ComparisonFactor? comparisonFactor = null,
        double maximumSelectionPressure = OffspringSelectionGeneticAlgorithmDefaults.MaximumSelectionPressure,
        int offspringBatchSize = OffspringSelectionGeneticAlgorithmDefaults.OffspringBatchSize,
        bool compareBeforeMutation = OffspringSelectionGeneticAlgorithmDefaults.CompareBeforeMutation) =>
        new()
        {
            Creator = creator,
            Crossover = crossover,
            Mutator = mutator,
            Selector = selector ?? OffspringSelectionGeneticAlgorithmDefaults.Selector<TCandidate>(),
            Evaluator = evaluator ?? OffspringSelectionGeneticAlgorithmDefaults.Evaluator<TCandidate>(),
            Refiner = refiner,
            Terminator = terminator,
            Interceptor = interceptor,
            PopulationSize = populationSize,
            MaximumGenerations = maximumGenerations,
            MutationRate = mutationRate,
            Elites = elites,
            SuccessRatio = successRatio,
            ComparisonFactor = comparisonFactor ?? OffspringSelectionGeneticAlgorithmDefaults.ComparisonFactor,
            MaximumSelectionPressure = maximumSelectionPressure,
            OffspringBatchSize = offspringBatchSize,
            CompareBeforeMutation = compareBeforeMutation
        };
}
