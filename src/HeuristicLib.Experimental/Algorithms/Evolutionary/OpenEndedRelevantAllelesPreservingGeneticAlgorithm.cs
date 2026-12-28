using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Evolutionary;

public record OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>
    : IterativeAlgorithm<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, TCandidate, PopulationState<TCandidate>>
{
    /// <summary>Gets the number of candidates in the initial population. The expected value is positive.</summary>
    /// <remarks>Validation rejects zero or less, which leaves no population to evolve.</remarks>
    public required int PopulationSize { get; init; }
    public required IOperator<Creation, TCandidate> Creator { get; init; }
    public required IOperator<Crossover, TCandidate> Crossover { get; init; }
    public required IOperator<Mutation, TCandidate> Mutator { get; init; }
    public required IOperator<Selection, TCandidate> Selector { get; init; }
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = new ProblemEvaluator<TCandidate>();

    /// <summary>When due, reevaluate retained candidates before using them in this step. Null disables reevaluation.</summary>
    public ITrigger? Reevaluation { get; init; }

    /// <summary>
    /// Gets the best candidates of the previous population that survive into the next one, in addition to the offspring that
    /// are kept. An integer is an exact count, which is expected to be nonnegative. A fraction is a share of
    /// <see cref="PopulationSize"/>, rounded up and expected in <c>[0, 1]</c>, so <c>0.05</c> keeps five percent.
    /// </summary>
    /// <remarks>
    /// The population changes its size during the run, but the share always refers to the configured
    /// <see cref="PopulationSize"/>. <see cref="CountOrFraction.ToCount"/> describes the rounding, by which a positive share
    /// keeps at least one candidate. A value at most zero and <c>NaN</c> keep none. A larger value keeps at most the whole
    /// previous population.
    /// </remarks>
    public CountOrFraction Elites { get; init; } = 1;
    /// <summary>Gets the number of offspring created and evaluated in each generation. The expected value is positive.</summary>
    /// <remarks>Zero creates none, so only the elites survive. Validation rejects a negative value.</remarks>
    public required int MaxEffort { get; init; }
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }
    /// <summary>
    /// Gets the generation limit, or <see langword="null"/> for no limit. The expected value is positive.
    /// </summary>
    /// <remarks>A nonpositive limit completes before the first generation is produced.</remarks>
    public int? MaximumGenerations { get; init; }

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, int> PopulationSizeParameter { get; } =
        new(nameof(PopulationSize), static algorithm => algorithm.PopulationSize, static (algorithm, value) => algorithm with { PopulationSize = value });

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value });

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, IOperator<Crossover, TCandidate>> CrossoverParameter { get; } =
        new(nameof(Crossover), static algorithm => algorithm.Crossover, static (algorithm, value) => algorithm with { Crossover = value });

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static algorithm => algorithm.Mutator, static (algorithm, value) => algorithm with { Mutator = value });

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, IOperator<Selection, TCandidate>> SelectorParameter { get; } =
        new(nameof(Selector), static algorithm => algorithm.Selector, static (algorithm, value) => algorithm with { Selector = value });

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, ITrigger?> ReevaluationParameter { get; } =
        new(nameof(Reevaluation), static algorithm => algorithm.Reevaluation, static (algorithm, value) => algorithm with { Reevaluation = value });

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, CountOrFraction> ElitesParameter { get; } =
        new(nameof(Elites), static algorithm => algorithm.Elites, static (algorithm, value) => algorithm with { Elites = value });

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, int> MaxEffortParameter { get; } =
        new(nameof(MaxEffort), static algorithm => algorithm.MaxEffort, static (algorithm, value) => algorithm with { MaxEffort = value });

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static algorithm => algorithm.Refiner, static (algorithm, value) => algorithm with { Refiner = value });

    public static Parameter<OpenEndedRelevantAllelesPreservingGeneticAlgorithm<TCandidate>, int?> MaximumGenerationsParameter { get; } =
        new(nameof(MaximumGenerations), static algorithm => algorithm.MaximumGenerations, static (algorithm, value) => algorithm with { MaximumGenerations = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PopulationSizeParameter, CreatorParameter, CrossoverParameter, MutatorParameter, SelectorParameter, EvaluatorParameter, ReevaluationParameter, ElitesParameter, MaxEffortParameter, RefinerParameter, MaximumGenerationsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(PopulationSize > 0, PopulationSizeParameter, "must be positive");
        context.Require(MaxEffort >= 0, MaxEffortParameter, "must not be negative");
        if (Elites.ToCount(referenceCount: 1) > 0)
            context.RequireTotalOrder(ElitesParameter);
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
            PopulationSize, Elites.ToCount(PopulationSize), MaxEffort, MaximumGenerations, scope.Problem);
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
        int elites,
        int maxEffort,
        int? maximumGenerations,
        IProblem problem)
        : IterativeAlgorithmExecutor<PopulationState<TCandidate>>(interceptor)
    {
        // The share of the better parent's objective vector in the one an offspring has to dominate.
        private const double Strictness = 1.0;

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
            if (reevaluation?.IsDue() == true && oldPopulation.Count > 0)
            {
                // Members that a limit has no evaluation left for keep their old quality.
                var qualities = evaluator.EvaluateWithinLimit(previousState.Population.Candidates, random.Fork(nameof(Reevaluation)));
                oldPopulation = oldPopulation
                    .Select((member, i) => i < qualities.Count
                        ? member.Candidate.ToEvaluated(qualities[i])
                        : member)
                    .ToArray();
            }

            IReadOnlyList<EvaluatedCandidate<TCandidate>> newPop;

            if (oldPopulation.Count <= 0)
            {
                var initialCandidates = creator.Create(populationSize, random.Fork(nameof(Creator)));
                if (refiner is not null)
                {
                    initialCandidates = refiner.Refine(initialCandidates, random.Fork(nameof(Refiner)));
                }

                newPop = initialCandidates.ToEvaluated(evaluator.Evaluate(initialCandidates, random.Fork(nameof(Evaluator))));
            }
            else
            {
                var selected = selector.Select(oldPopulation, maxEffort * 2, random.Fork(nameof(Selector)));
                var population = crossover.Cross(selected.ToParents(), random.Fork(nameof(Crossover)));
                population = mutator.Mutate(population, random.Fork(nameof(Mutator)));
                if (refiner is not null)
                {
                    population = refiner.Refine(population, random.Fork(nameof(Refiner)));
                }

                newPop = population.ToEvaluated(evaluator.Evaluate(population, random.Fork(nameof(Evaluator))))
                    .Zip(selected.ToEvaluatedCandidatesPairs())
                    .Where(pair => pair.Item1.ObjectiveVector
                        .Dominates(Combine(pair.Item2, problem.Objective, Strictness), problem.Objective))
                    .Select(pair => pair.Item1).ToArray();
            }

            var eliteCount = Math.Clamp(elites, 0, oldPopulation.Count);
            var targetPopulationSize = eliteCount + newPop.Count;
            var newPopulation = ElitismReplacer.Replace(oldPopulation, newPop, problem.Objective, targetPopulationSize, eliteCount);

            return Population.From(newPopulation).ToPopulationState();
        }

        private static ObjectiveVector Combine(Parents<EvaluatedCandidate<TCandidate>> parents, ObjectiveDirections problemObjective, double strictness)
        {
            var o1 = parents.Parent1.ObjectiveVector;
            var o2 = parents.Parent2.ObjectiveVector;
            if (o2.Dominates(o1, problemObjective))
            {
                (o1, o2) = (o2, o1);
            }

            return strictness switch
            {
                >= 1.0 => o1,
                <= 0.0 => o2,
                _ => new ObjectiveVector(o1.Zip(o2).Select(pair => pair.Item1 * strictness + pair.Item2 * (1.0 - strictness)).ToArray())
            };
        }
    }
}
