using System.Globalization;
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
/// Scheme for Genetic Algorithms, Adaptive and Natural Computing Algorithms, Springer. The paper fills the places left
/// for unsuccessful offspring with randomly chosen ones; here they go to the first ones created, as in HeuristicLab's
/// variant. A generation that reaches <see cref="MaximumSelectionPressure"/> is filled with the next offspring created,
/// which the paper leaves open. The paper raises the comparison factor from zero to one during the run; the default here
/// is fixed at one, as in the first of its experiments.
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

    /// <summary>When due, evaluate the retained population once before selection. Null disables reevaluation.</summary>
    public ITrigger? Reevaluation { get; init; }
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.MaximumGenerations"/>
    public int? MaximumGenerations { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.MaximumGenerations;

    /// <summary>
    /// Gets the number of candidates of the previous population that replace the worst offspring. The expected value is
    /// nonnegative and below <see cref="PopulationSize"/>.
    /// </summary>
    /// <remarks>
    /// Elites replace offspring after the generation is complete, so they lower neither the required successes nor the
    /// selection pressure. A nonpositive value keeps none. A larger value keeps at most <see cref="PopulationSize"/>
    /// members, which is the whole previous population unless a run starts from a larger one.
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

    /// <summary>
    /// Gets the factor that places the quality an offspring has to beat between the qualities of its parents, from 0 at the
    /// worse parent to 1 at the better one. The expected factors are in <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// <see cref="Algorithms.ComparisonFactor"/> describes factors outside that range. A schedule that needs the number of
    /// generations is reported by validation when <see cref="MaximumGenerations"/> is null.
    /// </remarks>
    public ComparisonFactor ComparisonFactor { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.ComparisonFactor;

    /// <summary>
    /// Gets the selection pressure from which a generation accepts every further offspring. The run ends after that
    /// generation. Use <see langword="null"/> to disable the pressure limit. The expected numeric value is above one.
    /// </summary>
    /// <remarks>
    /// The selection pressure is the number of offspring compared so far per population member. The limit applies from
    /// the first whole offspring at or above it, and filling the remaining places adds at most one offspring per member.
    /// A nonpositive value accepts every offspring from the start. Positive infinity and <c>NaN</c> also leave the limit
    /// unreachable. With no reachable pressure limit, a generation can continue indefinitely if too few offspring succeed.
    /// </remarks>
    public double? MaximumSelectionPressure { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.MaximumSelectionPressure;

    /// <summary>Gets the number of offspring created and evaluated together. The expected value is positive.</summary>
    /// <remarks>
    /// Every batch is evaluated completely. The offspring left over once the population is full, at most one fewer than
    /// a batch, are discarded without being compared or counted towards the selection pressure. Sizes below one act as
    /// one, and sizes above half of <see cref="int.MaxValue"/> act as that, the most parent pairs one selection can
    /// return.
    /// </remarks>
    public int OffspringBatchSize { get; init; } = OffspringSelectionGeneticAlgorithmDefaults.OffspringBatchSize;

    /// <summary>Gets whether offspring are compared with their parents before mutation instead of after it.</summary>
    /// <remarks>
    /// Every offspring is then refined and evaluated right after crossover for the comparison. An offspring that is
    /// mutated afterwards is refined and evaluated a second time, so each offspring needs on average
    /// <c>1 + MutationRate</c> refinements and evaluations instead of one. The population receives the mutated offspring
    /// with its new quality, but whether it succeeded was decided before mutation.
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

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, ITrigger?> ReevaluationParameter { get; } =
        new(nameof(Reevaluation), static algorithm => algorithm.Reevaluation, static (algorithm, value) => algorithm with { Reevaluation = value });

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

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, double?> MaximumSelectionPressureParameter { get; } =
        new(nameof(MaximumSelectionPressure), static algorithm => algorithm.MaximumSelectionPressure, static (algorithm, value) => algorithm with { MaximumSelectionPressure = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, int> OffspringBatchSizeParameter { get; } =
        new(nameof(OffspringBatchSize), static algorithm => algorithm.OffspringBatchSize, static (algorithm, value) => algorithm with { OffspringBatchSize = value });

    public static Parameter<OffspringSelectionGeneticAlgorithm<TCandidate>, bool> CompareBeforeMutationParameter { get; } =
        new(nameof(CompareBeforeMutation), static algorithm => algorithm.CompareBeforeMutation, static (algorithm, value) => algorithm with { CompareBeforeMutation = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PopulationSizeParameter, CreatorParameter, CrossoverParameter, MutatorParameter, TerminatorParameter, EvaluatorParameter, ReevaluationParameter, RefinerParameter, MaximumGenerationsParameter, ElitesParameter, MutationRateParameter, SelectorParameter, SuccessRatioParameter, ComparisonFactorParameter, MaximumSelectionPressureParameter, OffspringBatchSizeParameter, CompareBeforeMutationParameter];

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
        var reevaluation = Reevaluation is null ? null : scope.CreateChildScope().Resolve(Reevaluation);
        var creator = scope.Resolve(Creator);
        var crossover = scope.Resolve(Crossover);
        var mutator = scope.Resolve(Mutator);
        var selector = scope.Resolve(Selector);
        var terminator = scope.ResolveOptional(Terminator);
        var refiner = scope.ResolveOptional(Refiner);

        return new Executor(interceptor, evaluator, reevaluation, creator, crossover, mutator, selector, terminator, refiner,
            PopulationSize, MaximumGenerations, Elites, MutationRate, GetRequiredSuccesses(), ComparisonFactor, MaximumSelectionPressure,
            Math.Clamp(OffspringBatchSize, 1, int.MaxValue / 2), CompareBeforeMutation, scope.Problem.Objective.Directions[0], scope.CancellationToken);
    }

    private int GetRequiredSuccesses()
    {
        // The comparison is false for NaN, which then requires no successes.
        if (!(SuccessRatio > 0))
            return 0;

        // In binary, 0.07 * 100 lies above 7, so the ratio is rounded up as the shortest decimal that names it. A ratio too
        // small for a decimal still requires one success.
        var ratio = decimal.Parse(Math.Min(SuccessRatio, 1).ToString(CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        return Math.Max(1, (int)Math.Ceiling(ratio * PopulationSize));
    }

    private sealed class Executor(
        IInterceptionExecutor<OffspringSelectionState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ITriggerExecutor? reevaluation,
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
        double? maximumSelectionPressure,
        int batchSize,
        bool compareBeforeMutation,
        ObjectiveDirection direction,
        CancellationToken cancellationToken)
        : IterativeAlgorithmExecutor<OffspringSelectionState<TCandidate>>(interceptor)
    {
        private readonly WeightedRouter<IMutationExecutor<TCandidate>?> mutationRouter = WeightedRouter.AtRate(mutator, mutationRate);

        protected override bool HasCompleted(int yieldedStateCount, OffspringSelectionState<TCandidate>? previousState)
        {
            return maximumGenerations is not null && yieldedStateCount >= maximumGenerations.Value;
        }

        protected override bool IsTerminalState(OffspringSelectionState<TCandidate> state, int yieldedStateCount, OffspringSelectionState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            return state.SelectionPressureLimitReached || terminator?.IsTerminalState(state, random) == true;
        }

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

            IReadOnlyList<EvaluatedCandidate<TCandidate>> oldPopulation = previousState.Population.EvaluatedCandidates;
            if (reevaluation?.IsDue() == true)
            {
                var candidates = previousState.Population.Candidates;
                oldPopulation = candidates.ToEvaluated(evaluator.Evaluate(candidates, random.Fork(nameof(Reevaluation))));
            }

            var factor = GetFactor(previousState.Generation);
            var accepted = new List<EvaluatedCandidate<TCandidate>>(populationSize);
            var unsuccessfulPlaces = populationSize - requiredSuccesses;
            var attempts = 0L;
            var successes = 0;
            var batch = 0;
            while (accepted.Count < populationSize)
            {
                // Without a pressure limit, a generation whose offspring never succeed does not end, so it checks before each batch.
                cancellationToken.ThrowIfCancellationRequested();
                // Every batch calls the same operators, so its index keeps it from repeating the offspring of the first.
                var batchRandom = random.Fork(batch++);
                // A selector can return fewer parents than requested, such as the best ones of a small population.
                var parents = selector.Select(oldPopulation, batchSize * 2, batchRandom.Fork(nameof(Selector)));
                var pairs = parents.ToParents();
                if (pairs.Length == 0)
                    throw new InvalidOperationException($"The selector returned {parents.Count} parents, which leaves no pair to create offspring from.");

                var offspring = crossover.Cross(pairs, batchRandom.Fork(nameof(Crossover)));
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

                // Each offspring is compared with the pair at its position.
                if (compared.Count != pairs.Length)
                    throw new InvalidOperationException($"Crossover and refinement returned {compared.Count} offspring for {pairs.Length} pairs of parents.");

                for (var i = 0; i < pairs.Length && accepted.Count < populationSize; i++)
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

        // Computed like the state's selection pressure, because 1.1 * 100 lies above the 110 attempts that report 1.1.
        private bool IsLimitReached(long attempts) =>
            maximumSelectionPressure is { } limit && attempts / (double)populationSize >= limit;

        private bool IsSuccessful(EvaluatedCandidate<TCandidate> offspring, EvaluatedCandidate<TCandidate> parent1, EvaluatedCandidate<TCandidate> parent2, double factor)
        {
            var worse = Math.Max(GetCost(parent1), GetCost(parent2));
            var better = Math.Min(GetCost(parent1), GetCost(parent2));
            return GetCost(offspring) < GetThreshold(worse, better, factor);
        }

        // The cost at the factor's position from the worse to the better cost.
        private static double GetThreshold(double worse, double better, double factor)
        {
            // Interpolation can round above equal costs, which would let a copy of the parents succeed.
            if (worse.Equals(better) || factor.Equals(1))
                return better;

            if (factor.Equals(0))
                return worse;

            // An infinite cost is infinitely far from the other one, so every position before it lies at infinity.
            if (double.IsPositiveInfinity(worse) && factor < 1)
                return double.PositiveInfinity;

            if (double.IsNegativeInfinity(better) && factor > 0)
                return double.NegativeInfinity;

            // Weighting each parent avoids rounding their difference first, and the clamp keeps rounding between them.
            if (factor is > 0 and < 1)
                return Math.Clamp(double.Lerp(worse, better, factor), better, worse);

            // Each form of extrapolation can overflow where the other does not, and an infinite factor gives an infinite one.
            var extrapolated = worse + (factor * (better - worse));
            if (double.IsFinite(extrapolated))
                return extrapolated;

            var weighted = double.Lerp(worse, better, factor);
            return double.IsFinite(weighted) ? weighted : extrapolated;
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
        double? maximumSelectionPressure = OffspringSelectionGeneticAlgorithmDefaults.MaximumSelectionPressure,
        int offspringBatchSize = OffspringSelectionGeneticAlgorithmDefaults.OffspringBatchSize,
        bool compareBeforeMutation = OffspringSelectionGeneticAlgorithmDefaults.CompareBeforeMutation,
        ITrigger? reevaluation = null)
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
            Reevaluation = reevaluation,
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
    /// The result runs against any single-objective problem over that search space. Pass the problem instead when that problem's own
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
        double? maximumSelectionPressure = OffspringSelectionGeneticAlgorithmDefaults.MaximumSelectionPressure,
        int offspringBatchSize = OffspringSelectionGeneticAlgorithmDefaults.OffspringBatchSize,
        bool compareBeforeMutation = OffspringSelectionGeneticAlgorithmDefaults.CompareBeforeMutation,
        ITrigger? reevaluation = null)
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
            Reevaluation = reevaluation,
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
        double? maximumSelectionPressure = OffspringSelectionGeneticAlgorithmDefaults.MaximumSelectionPressure,
        int offspringBatchSize = OffspringSelectionGeneticAlgorithmDefaults.OffspringBatchSize,
        bool compareBeforeMutation = OffspringSelectionGeneticAlgorithmDefaults.CompareBeforeMutation,
        ITrigger? reevaluation = null)
    {
        return new()
        {
            Creator = creator,
            Crossover = crossover,
            Mutator = mutator,
            Selector = selector ?? OffspringSelectionGeneticAlgorithmDefaults.Selector<TCandidate>(),
            Evaluator = evaluator ?? OffspringSelectionGeneticAlgorithmDefaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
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
}
