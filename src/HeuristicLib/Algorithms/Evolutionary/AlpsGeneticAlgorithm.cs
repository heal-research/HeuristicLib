using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Decoding;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// A genetic algorithm with an age-layered population structure (ALPS). It keeps young candidates apart from older, better
/// ones and regularly starts over in its bottom layer, so the search does not converge prematurely.
/// </summary>
/// <remarks>
/// A candidate's age counts the generations its genetic material has been in the population. The layers hold
/// <see cref="AgedCandidate{TCandidate}"/>s, which keep the generation that material entered, so a candidate ages with
/// every generation without changing. Every generation does the following:
/// <list type="number">
/// <item>Each layer selects parents among its own members and those of the next <see cref="MatingPoolRange"/> younger
/// layers, and fills <see cref="LayerSize"/> places with its own elites and offspring. An offspring's birth generation
/// blends those of its parents, weighted by <see cref="AgeInheritance"/>, so it is one generation older than its parents
/// were. A layer without members, such as a layer that just opened, selects among the younger layers of its mating
/// pool, and at least among the layer below.</item>
/// <item>Every <see cref="AgeGap"/> generations, the bottom layer is filled with new random candidates instead.</item>
/// <item>The next layer opens once the run is as old as the age limit of the oldest open layer.</item>
/// <item>Members older than their layer's age limit move to the next layer, which keeps its best
/// <see cref="LayerSize"/> members. The last layer has no age limit.</item>
/// </list>
/// The selector works on aged candidates, so each parent brings its birth generation along. Every other operator works
/// on the problem's candidates, and the algorithm sets the birth generations. Each generation, a reseeded layer calls
/// the creator. Any other layer with places for offspring calls the selector on its mating pool, the crossover on the
/// selected parents and the mutator on their offspring. A layer then calls the refiner and the evaluator on its new
/// candidates. Each of these calls sees the candidates of one layer, or of its mating pool. The terminator and the
/// interceptor see the whole <see cref="AlpsState{TCandidate}"/> once per generation.
/// <para>
/// Described by Hornby (2006), ALPS: The Age-Layered Population Structure for Reducing the Problem of Premature
/// Convergence, Proceedings of the Genetic and Evolutionary Computation Conference. Every surviving member ages, not
/// only those used as parents. A candidate is a member of one layer only, so reseeding also replaces the best candidate
/// when it is in the bottom layer. The bottom layer creates no offspring in the generation that reseeds it, and a new
/// layer opens with one round of offspring.
/// </para>
/// <para>
/// With one layer there is no age limit, and the reseeding restarts the run every <see cref="AgeGap"/> generations. A
/// bottom layer without members is reseeded at once.
/// </para>
/// </remarks>
[Configuration("AlpsGeneticAlgorithm")]
public record AlpsGeneticAlgorithm<TCandidate>
    : IterativeAlgorithm<AlpsGeneticAlgorithm<TCandidate>, TCandidate, AlpsState<TCandidate>>
{
    /// <summary>Gets the number of candidates in each layer. The expected value is positive.</summary>
    /// <remarks>Validation rejects zero or less, which leaves no population to evolve.</remarks>
    public int LayerSize { get; init; } = AlpsGeneticAlgorithmDefaults.LayerSize;

    /// <summary>
    /// The number of layers the run can open, or <see langword="null"/> to set no limit. The expected value is
    /// positive.
    /// </summary>
    /// <remarks>
    /// Layers open one after another during the run according to <see cref="AgingScheme"/> and <see cref="AgeGap"/>.
    /// Values below one act as one. A run from a state with more layers than the configured limit fails.
    /// </remarks>
    public int? NumberOfLayers { get; init; } = AlpsGeneticAlgorithmDefaults.NumberOfLayers;

    /// <summary>
    /// Gets the number of generations between two reseedings of the bottom layer, which also scales the age limits of
    /// <see cref="AgingScheme"/>. The expected value is positive.
    /// </summary>
    /// <remarks>Values below one act as one.</remarks>
    public int AgeGap { get; init; } = AlpsGeneticAlgorithmDefaults.AgeGap;

    /// <summary>Gets the growth of the age limits from layer to layer.</summary>
    public AgingScheme AgingScheme { get; init; } = AlpsGeneticAlgorithmDefaults.AgingScheme;

    /// <summary>
    /// Gets the number of younger layers whose members are parents of a layer's offspring, besides the layer's own. The
    /// expected value is nonnegative, and the usual one is one.
    /// </summary>
    /// <remarks>Values below zero act as zero. A value of at least the number of layers takes all younger layers.</remarks>
    public int MatingPoolRange { get; init; } = AlpsGeneticAlgorithmDefaults.MatingPoolRange;

    /// <summary>
    /// Gets the weight of the older parent's age in the age of an offspring. The expected value is between zero, for the
    /// younger parent's age, and one, for the older parent's age.
    /// </summary>
    /// <remarks>
    /// An offspring's age is one more than <c>weight * older + (1 - weight) * younger</c>. Values outside the expected
    /// range follow the same formula, so the inherited age then lies beyond one of the parents' ages. Validation rejects a
    /// weight that is not finite, which gives no age.
    /// </remarks>
    public double AgeInheritance { get; init; } = AlpsGeneticAlgorithmDefaults.AgeInheritance;

    /// <summary>Gets the creator of the candidates that seed the bottom layer, at the start and at every reseeding.</summary>
    public required IOperator<Creation, TCandidate> Creator { get; init; }

    /// <summary>Gets the crossover that combines two selected parents into each offspring of a layer.</summary>
    public required IOperator<Crossover, TCandidate> Crossover { get; init; }

    /// <summary>Gets the mutator of the offspring. Each is mutated with the probability <see cref="MutationRate"/>.</summary>
    public required IOperator<Mutation, TCandidate> Mutator { get; init; }

    /// <summary>Gets the selector of the parents in each layer.</summary>
    /// <remarks>
    /// It selects aged candidates, so each parent brings its birth generation along. It is set up for a problem over aged
    /// candidates, which evaluates the problem's candidates they hold. Validation checks it without that problem, so a
    /// requirement on the objective, such as a total order, fails only during the run.
    /// </remarks>
    public IOperator<Selection, AgedCandidate<TCandidate>> Selector { get; init; } = AlpsGeneticAlgorithmDefaults.Selector<TCandidate>();

    /// <summary>Gets the evaluator of the created candidates and the offspring, which also reevaluates retained populations.</summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = AlpsGeneticAlgorithmDefaults.Evaluator<TCandidate>();

    /// <summary>When due, evaluate the retained population once before selection. Null disables reevaluation.</summary>
    public ITrigger? Reevaluation { get; init; }

    /// <summary>
    /// Gets the best members each layer keeps from its own members. An integer is an exact count, which is expected to be
    /// nonnegative and below <see cref="LayerSize"/>. A fraction is a share of <see cref="LayerSize"/>, rounded up and
    /// expected in <c>[0, 1]</c>, so <c>0.05</c> keeps five percent.
    /// </summary>
    /// <remarks>
    /// <see cref="CountOrFraction.ToCount"/> describes the rounding, by which a positive share keeps at least one member.
    /// The share is the same for a layer with fewer members. A value at most zero and <c>NaN</c> keep none. A value of at
    /// least <see cref="LayerSize"/> leaves no places for offspring in a full layer, so only reseeding and members from the
    /// layer below add candidates there. A layer with fewer members, such as a new one or one whose members moved up, fills
    /// its empty places with offspring.
    /// </remarks>
    public CountOrFraction Elites { get; init; } = AlpsGeneticAlgorithmDefaults.Elites;

    /// <summary>
    /// Gets the refiner of the created candidates and the offspring, applied before their evaluation, or
    /// <see langword="null"/> for no refinement.
    /// </summary>
    /// <remarks>It has to return one candidate for each it receives, in the same order, because a candidate's birth generation follows from its position.</remarks>
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }

    /// <summary>Gets the terminator that can end the run after any generation.</summary>
    /// <remarks>
    /// It sees the whole <see cref="AlpsState{TCandidate}"/>. A terminator written for a population, such as
    /// <see cref="TargetTerminator{TCandidate}"/>, reads the problem's candidates of all layers.
    /// </remarks>
    public IOperator<Termination, TCandidate>? Terminator { get; init; }

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.MaximumGenerations"/>
    public int? MaximumGenerations { get; init; } = AlpsGeneticAlgorithmDefaults.MaximumGenerations;

    /// <inheritdoc cref="GeneticAlgorithm{TCandidate}.MutationRate"/>
    public double MutationRate { get; init; } = AlpsGeneticAlgorithmDefaults.MutationRate;

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, int> LayerSizeParameter { get; } =
        new(nameof(LayerSize), static algorithm => algorithm.LayerSize, static (algorithm, value) => algorithm with { LayerSize = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, int?> NumberOfLayersParameter { get; } =
        new(nameof(NumberOfLayers), static algorithm => algorithm.NumberOfLayers, static (algorithm, value) => algorithm with { NumberOfLayers = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, int> AgeGapParameter { get; } =
        new(nameof(AgeGap), static algorithm => algorithm.AgeGap, static (algorithm, value) => algorithm with { AgeGap = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, AgingScheme> AgingSchemeParameter { get; } =
        new(nameof(AgingScheme), static algorithm => algorithm.AgingScheme, static (algorithm, value) => algorithm with { AgingScheme = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, int> MatingPoolRangeParameter { get; } =
        new(nameof(MatingPoolRange), static algorithm => algorithm.MatingPoolRange, static (algorithm, value) => algorithm with { MatingPoolRange = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, double> AgeInheritanceParameter { get; } =
        new(nameof(AgeInheritance), static algorithm => algorithm.AgeInheritance, static (algorithm, value) => algorithm with { AgeInheritance = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, IOperator<Crossover, TCandidate>> CrossoverParameter { get; } =
        new(nameof(Crossover), static algorithm => algorithm.Crossover, static (algorithm, value) => algorithm with { Crossover = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static algorithm => algorithm.Mutator, static (algorithm, value) => algorithm with { Mutator = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, IOperator<Selection, AgedCandidate<TCandidate>>> SelectorParameter { get; } =
        new(nameof(Selector), static algorithm => algorithm.Selector, static (algorithm, value) => algorithm with { Selector = value })
        {
            ChildExecution = AgedExecution,
            ChildSearchSpace = AgedSearchSpaceOf
        };

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, ITrigger?> ReevaluationParameter { get; } =
        new(nameof(Reevaluation), static algorithm => algorithm.Reevaluation, static (algorithm, value) => algorithm with { Reevaluation = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, CountOrFraction> ElitesParameter { get; } =
        new(nameof(Elites), static algorithm => algorithm.Elites, static (algorithm, value) => algorithm with { Elites = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static algorithm => algorithm.Refiner, static (algorithm, value) => algorithm with { Refiner = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, IOperator<Termination, TCandidate>?> TerminatorParameter { get; } =
        new(nameof(Terminator), static algorithm => algorithm.Terminator, static (algorithm, value) => algorithm with { Terminator = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, int?> MaximumGenerationsParameter { get; } =
        new(nameof(MaximumGenerations), static algorithm => algorithm.MaximumGenerations, static (algorithm, value) => algorithm with { MaximumGenerations = value });

    public static Parameter<AlpsGeneticAlgorithm<TCandidate>, double> MutationRateParameter { get; } =
        new(nameof(MutationRate), static algorithm => algorithm.MutationRate, static (algorithm, value) => algorithm with { MutationRate = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [LayerSizeParameter, NumberOfLayersParameter, AgeGapParameter, AgingSchemeParameter, MatingPoolRangeParameter, AgeInheritanceParameter, CreatorParameter, CrossoverParameter, MutatorParameter, SelectorParameter, EvaluatorParameter, ReevaluationParameter, ElitesParameter, RefinerParameter, TerminatorParameter, MaximumGenerationsParameter, MutationRateParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    // Elites are the best of a layer, and a full layer keeps the best of the members that move up to it.
    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(LayerSize > 0, LayerSizeParameter, "must be positive");
        context.Require(double.IsFinite(AgeInheritance), AgeInheritanceParameter, "must be finite");
        if (Elites.ToCount(referenceCount: 1) > 0)
            context.RequireTotalOrder(ElitesParameter);
        if (NumberOfLayers is null or > 1)
            context.RequireTotalOrder(NumberOfLayersParameter);
    }

    // The selector works on aged candidates, for a problem that evaluates the problem's candidates they hold.
    private static ExecutionSignature AgedExecution(ExecutionSignature execution)
    {
        return new(typeof(AgedSearchSpace<TCandidate>), typeof(IProblem<AgedCandidate<TCandidate>, AgedSearchSpace<TCandidate>>), execution.SearchState);
    }

    private static TypedSearchSpace? AgedSearchSpaceOf(AlpsGeneticAlgorithm<TCandidate> algorithm, ISearchSpace searchSpace)
    {
        return searchSpace is ISearchSpace<TCandidate> problemSearchSpace ? TypedSearchSpace.Of(AgedCandidateDecoder.Instance.DeriveSearchSpace(problemSearchSpace)) : null;
    }

    protected override IterativeAlgorithmExecutor<AlpsState<TCandidate>> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, AlpsState<TCandidate>> scope)
    {
        var agedProblem = new DecodedProblem<AgedCandidate<TCandidate>, AgedSearchSpace<TCandidate>, TCandidate, TSearchSpace, TProblem>(scope.Problem, AgedCandidateDecoder.Instance);
        var agedScope = scope.For<AgedCandidate<TCandidate>, AgedSearchSpace<TCandidate>, IProblem<AgedCandidate<TCandidate>, AgedSearchSpace<TCandidate>>, AlpsState<TCandidate>>(agedProblem);
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var reevaluation = Reevaluation is null ? null : scope.CreateChildScope().Resolve(Reevaluation);
        var creator = scope.Resolve(Creator);
        var crossover = scope.Resolve(Crossover);
        var mutator = scope.Resolve(Mutator);
        var selector = agedScope.Resolve(Selector);
        var refiner = scope.ResolveOptional(Refiner);
        var terminator = scope.ResolveOptional(Terminator);
        int? numberOfLayers = NumberOfLayers is int limit ? Math.Max(limit, 1) : null;
        return new Executor(interceptor, evaluator, reevaluation, creator, crossover, mutator, selector, refiner, terminator,
            LayerSize, numberOfLayers, Math.Max(AgeGap, 1), AgingScheme, Math.Max(MatingPoolRange, 0), AgeInheritance,
            Math.Clamp(Elites.ToCount(LayerSize), 0, LayerSize), MaximumGenerations, MutationRate, scope.Problem.Objective);
    }

    private sealed record AgedCandidateDecoder : IDecoder<AgedCandidate<TCandidate>, AgedSearchSpace<TCandidate>, TCandidate, ISearchSpace<TCandidate>>
    {
        public static AgedCandidateDecoder Instance { get; } = new();

        public AgedSearchSpace<TCandidate> DeriveSearchSpace(ISearchSpace<TCandidate> searchSpace) => new(searchSpace);

        public TCandidate Decode(AgedCandidate<TCandidate> genotype, ISearchSpace<TCandidate> searchSpace) => genotype.Candidate;
    }

    private sealed class Executor(
        IInterceptionExecutor<AlpsState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ITriggerExecutor? reevaluation,
        ICreationExecutor<TCandidate> creator,
        ICrossoverExecutor<TCandidate> crossover,
        IMutationExecutor<TCandidate> mutator,
        ISelectionExecutor<AgedCandidate<TCandidate>> selector,
        IRefinementExecutor<TCandidate>? refiner,
        ITerminationExecutor<AlpsState<TCandidate>>? terminator,
        int layerSize,
        int? numberOfLayers,
        int ageGap,
        AgingScheme agingScheme,
        int matingPoolRange,
        double ageInheritance,
        int elites,
        int? maximumGenerations,
        double mutationRate,
        ObjectiveDirections objective)
        : IterativeAlgorithmExecutor<AlpsState<TCandidate>>(interceptor)
    {
        private readonly WeightedRouter<IMutationExecutor<TCandidate>?> mutationRouter = WeightedRouter.AtRate(mutator, mutationRate);

        protected override bool HasCompleted(int yieldedStateCount, AlpsState<TCandidate>? previousState)
        {
            return maximumGenerations is not null && yieldedStateCount >= maximumGenerations.Value;
        }

        protected override bool IsTerminalState(AlpsState<TCandidate> state, int yieldedStateCount, AlpsState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            return terminator?.IsTerminalState(state, random) == true;
        }

        protected override AlpsState<TCandidate> ExecuteStep(AlpsState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            // The first step is a generation without previous layers. It opens the bottom layer and seeds it.
            var previousLayers = previousState?.Layers ?? [];
            if (numberOfLayers is int limit && previousLayers.Count > limit)
                throw new InvalidOperationException($"The state that {nameof(AlpsGeneticAlgorithm)} continues from has {previousLayers.Count} layers, but its {nameof(NumberOfLayers)} allows {limit}.");

            if (previousState is not null && reevaluation?.IsDue() == true)
                previousLayers = Reevaluate(previousLayers, random.Fork(nameof(Reevaluation)));

            var generation = previousState is null ? 0 : checked(previousState.Generation + 1);
            var canOpenLayer = numberOfLayers is null || previousLayers.Count < numberOfLayers.Value;
            var opensLayer = previousLayers.IsEmpty || (canOpenLayer && generation >= GetAgeLimit(previousLayers.Count - 1));
            var seedsBottomLayer = previousLayers.IsEmpty || previousLayers[0].EvaluatedCandidates.IsEmpty || generation % ageGap == 0;

            var layers = new List<EvaluatedCandidate<AgedCandidate<TCandidate>>>[previousLayers.Count + (opensLayer ? 1 : 0)];
            for (var layer = 0; layer < layers.Length; layer++)
            {
                var layerRandom = random.Fork(layer);
                layers[layer] = layer == 0 && seedsBottomLayer ? Seed(generation, layerRandom) : Reproduce(previousLayers, layer, layerRandom);
            }

            PromoteMembersAboveTheAgeLimit(layers, generation);
            return new()
            {
                Layers = [.. layers.Select(members => Population.From(members))],
                Generation = generation
            };
        }

        private ValueArray<Population<AgedCandidate<TCandidate>>> Reevaluate(ValueArray<Population<AgedCandidate<TCandidate>>> layers, IRandomNumberGenerator random)
        {
            // Refresh each member once before it can enter multiple mating pools. Keep its birth generation.
            var refreshed = layers.ToArray();
            for (var layer = 0; layer < layers.Count; layer++)
            {
                var members = layers[layer].Candidates;
                if (members.IsEmpty)
                    continue;

                // Members that a limit has no evaluation left for keep their old quality.
                var scores = evaluator.EvaluateWithinLimit([.. members.Select(member => member.Candidate)], random.Fork(layer));
                refreshed[layer] = Population.From([
                    .. layers[layer].EvaluatedCandidates.Select((member, i) => i < scores.Count
                        ? member.Candidate.ToEvaluated(scores[i])
                        : member)
                ]);
            }

            return [.. refreshed];
        }

        private List<EvaluatedCandidate<AgedCandidate<TCandidate>>> Seed(int generation, IRandomNumberGenerator random)
        {
            var created = creator.Create(layerSize, random.Fork(nameof(Creator)));
            RequireOneCandidatePerBirthGeneration(nameof(Creator), created.Count, layerSize);
            return Evaluate(created, [.. Enumerable.Repeat((double)generation, layerSize)], random);
        }

        // An elite keeps its birth generation, so it ages by one generation like every other member.
        private List<EvaluatedCandidate<AgedCandidate<TCandidate>>> Reproduce(ValueArray<Population<AgedCandidate<TCandidate>>> previousLayers, int layer, IRandomNumberGenerator random)
        {
            var own = layer < previousLayers.Count ? previousLayers[layer].EvaluatedCandidates : [];
            var youngerLayers = Math.Min(own.IsEmpty ? Math.Max(matingPoolRange, 1) : matingPoolRange, layer);
            var pool = own.Concat(Enumerable.Range(1, youngerLayers).SelectMany(distance => previousLayers[layer - distance].EvaluatedCandidates)).ToArray();

            var members = elites == 0 ? [] : own.OrderBy(member => member.ObjectiveVector, objective.GetRequiredTotalOrder()).Take(elites).ToList();
            var offspringCount = layerSize - members.Count;
            if (offspringCount == 0 || pool.Length == 0)
                return members;

            var parents = selector.Select(pool, offspringCount * 2, random.Fork(nameof(Selector))).ToParents();
            var offspring = crossover.Cross([.. parents.Select(pair => Parents.From(pair.Parent1.Candidate, pair.Parent2.Candidate))], random.Fork(nameof(Crossover)));
            RequireOneCandidatePerBirthGeneration(nameof(Crossover), offspring.Count, parents.Length);
            offspring = mutationRouter.Route(offspring, random.Fork(nameof(Mutator)), (selected, batch, batchRandom) =>
                selected is null ? batch : selected.Mutate(batch, batchRandom));
            members.AddRange(Evaluate(offspring, [.. parents.Select(InheritBirthGeneration)], random));
            return members;
        }

        // The weighted age of the parents in the previous generation, plus the generation that passed since. Written from
        // the older parent, so that parents born together and the default weight of one give an exact birth generation.
        private double InheritBirthGeneration(Parents<AgedCandidate<TCandidate>> parents)
        {
            var (older, younger) = (Math.Min(parents.Parent1.BirthGeneration, parents.Parent2.BirthGeneration), Math.Max(parents.Parent1.BirthGeneration, parents.Parent2.BirthGeneration));
            return older + ((1 - ageInheritance) * (younger - older));
        }

        private List<EvaluatedCandidate<AgedCandidate<TCandidate>>> Evaluate(IReadOnlyList<TCandidate> candidates, IReadOnlyList<double> birthGenerations, IRandomNumberGenerator random)
        {
            if (refiner is not null)
            {
                candidates = refiner.Refine(candidates, random.Fork(nameof(Refiner)));
                RequireOneCandidatePerBirthGeneration(nameof(Refiner), candidates.Count, birthGenerations.Count);
            }

            var evaluated = candidates.ToEvaluated(evaluator.Evaluate(candidates, random.Fork(nameof(Evaluator))));
            return [.. evaluated.Zip(birthGenerations, (member, birthGeneration) =>
                EvaluatedCandidate.From(new AgedCandidate<TCandidate>(member.Candidate, birthGeneration), member.ObjectiveVector))];
        }

        // A candidate's birth generation follows from its position, so each operator returns one candidate for each it receives.
        private static void RequireOneCandidatePerBirthGeneration(string slot, int count, int expected)
        {
            if (count != expected)
                throw new InvalidOperationException($"The {slot} of {nameof(AlpsGeneticAlgorithm)} returned {count} candidates for {expected}, so their birth generations are unknown.");
        }

        // From the oldest layer down, so that no member moves twice.
        private void PromoteMembersAboveTheAgeLimit(List<EvaluatedCandidate<AgedCandidate<TCandidate>>>[] layers, int generation)
        {
            for (var layer = layers.Length - 2; layer >= 0; layer--)
            {
                var ageLimit = GetAgeLimit(layer);
                var promoted = layers[layer].Where(IsTooOld).ToArray();
                if (promoted.Length == 0)
                    continue;

                layers[layer].RemoveAll(IsTooOld);
                layers[layer + 1] = layers[layer + 1].Concat(promoted)
                    .OrderBy(member => member.ObjectiveVector, objective.GetRequiredTotalOrder())
                    .Take(layerSize)
                    .ToList();

                bool IsTooOld(EvaluatedCandidate<AgedCandidate<TCandidate>> member) => generation - member.Candidate.BirthGeneration > ageLimit;
            }
        }

        private double GetAgeLimit(int layer) => agingScheme.GetAgeLimit(layer) * ageGap;
    }
}

public static class AlpsGeneticAlgorithm
{
    /// <summary>
    /// Creates an ALPS genetic algorithm for a problem, asking the problem first and its search space second for every
    /// required operator the caller does not supply.
    /// </summary>
    /// <remarks>
    /// The creator, crossover and mutator are selected independently. An explicit argument wins, followed by a
    /// problem recommendation and then a search space recommendation. The selector, evaluator, aging scheme and elites come from
    /// <see cref="AlpsGeneticAlgorithmDefaults"/> when omitted. Other omitted operators remain null.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static AlpsGeneticAlgorithm<TCandidate> For<TProblem, TCandidate, TSearchSpace>(
        Problem<TProblem, TCandidate, TSearchSpace> problem,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Selection, AgedCandidate<TCandidate>>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<AlpsState<TCandidate>>, TCandidate>? interceptor = null,
        int layerSize = AlpsGeneticAlgorithmDefaults.LayerSize,
        int? numberOfLayers = AlpsGeneticAlgorithmDefaults.NumberOfLayers,
        int ageGap = AlpsGeneticAlgorithmDefaults.AgeGap,
        AgingScheme? agingScheme = null,
        int matingPoolRange = AlpsGeneticAlgorithmDefaults.MatingPoolRange,
        double ageInheritance = AlpsGeneticAlgorithmDefaults.AgeInheritance,
        int? maximumGenerations = AlpsGeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = AlpsGeneticAlgorithmDefaults.MutationRate,
        CountOrFraction? elites = null,
        ITrigger? reevaluation = null)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var recommendations = new OperatorRecommendationResolution(problem, problem.SearchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        crossover = recommendations.GetOrRecommend(nameof(crossover), crossover);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(AlpsGeneticAlgorithm));

        return Create(creator!, crossover!, mutator!, selector, evaluator, refiner, terminator, interceptor,
            layerSize, numberOfLayers, ageGap, agingScheme, matingPoolRange, ageInheritance, maximumGenerations, mutationRate, elites, reevaluation);
    }

    /// <summary>
    /// Creates an ALPS genetic algorithm from a search space's operator recommendations alone, with no problem instance.
    /// </summary>
    /// <remarks>
    /// The result runs against any problem over that search space. Pass the problem instead when that problem's own
    /// recommendations should be consulted.
    /// <para>
    /// The creator, crossover and mutator are selected independently. An explicit argument wins over the search
    /// space recommendation. The selector, evaluator, aging scheme and elites come from
    /// <see cref="AlpsGeneticAlgorithmDefaults"/> when omitted. Other omitted operators remain null.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static AlpsGeneticAlgorithm<TCandidate> For<TCandidate>(
        ISearchSpace<TCandidate> searchSpace,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Selection, AgedCandidate<TCandidate>>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<AlpsState<TCandidate>>, TCandidate>? interceptor = null,
        int layerSize = AlpsGeneticAlgorithmDefaults.LayerSize,
        int? numberOfLayers = AlpsGeneticAlgorithmDefaults.NumberOfLayers,
        int ageGap = AlpsGeneticAlgorithmDefaults.AgeGap,
        AgingScheme? agingScheme = null,
        int matingPoolRange = AlpsGeneticAlgorithmDefaults.MatingPoolRange,
        double ageInheritance = AlpsGeneticAlgorithmDefaults.AgeInheritance,
        int? maximumGenerations = AlpsGeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = AlpsGeneticAlgorithmDefaults.MutationRate,
        CountOrFraction? elites = null,
        ITrigger? reevaluation = null)
    {
        var recommendations = new OperatorRecommendationResolution(problem: null, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        crossover = recommendations.GetOrRecommend(nameof(crossover), crossover);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(AlpsGeneticAlgorithm));

        return Create(creator!, crossover!, mutator!, selector, evaluator, refiner, terminator, interceptor,
            layerSize, numberOfLayers, ageGap, agingScheme, matingPoolRange, ageInheritance, maximumGenerations, mutationRate, elites, reevaluation);
    }

    /// <summary>
    /// Creates an ALPS genetic algorithm from the operators it requires, inferring the candidate type from them. Every
    /// remaining member is optional and falls back to <see cref="AlpsGeneticAlgorithmDefaults"/>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="For{TProblem, TCandidate, TSearchSpace}"/> instead when a problem or search space should supply
    /// the operators.
    /// </remarks>
    public static AlpsGeneticAlgorithm<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Crossover, TCandidate> crossover,
        IOperator<Mutation, TCandidate> mutator,
        IOperator<Selection, AgedCandidate<TCandidate>>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Termination, TCandidate>? terminator = null,
        IOperator<Interception<AlpsState<TCandidate>>, TCandidate>? interceptor = null,
        int layerSize = AlpsGeneticAlgorithmDefaults.LayerSize,
        int? numberOfLayers = AlpsGeneticAlgorithmDefaults.NumberOfLayers,
        int ageGap = AlpsGeneticAlgorithmDefaults.AgeGap,
        AgingScheme? agingScheme = null,
        int matingPoolRange = AlpsGeneticAlgorithmDefaults.MatingPoolRange,
        double ageInheritance = AlpsGeneticAlgorithmDefaults.AgeInheritance,
        int? maximumGenerations = AlpsGeneticAlgorithmDefaults.MaximumGenerations,
        double mutationRate = AlpsGeneticAlgorithmDefaults.MutationRate,
        CountOrFraction? elites = null,
        ITrigger? reevaluation = null)
    {
        return new()
        {
            Creator = creator,
            Crossover = crossover,
            Mutator = mutator,
            Selector = selector ?? AlpsGeneticAlgorithmDefaults.Selector<TCandidate>(),
            Evaluator = evaluator ?? AlpsGeneticAlgorithmDefaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
            Refiner = refiner,
            Terminator = terminator,
            Interceptor = interceptor,
            LayerSize = layerSize,
            NumberOfLayers = numberOfLayers,
            AgeGap = ageGap,
            AgingScheme = agingScheme ?? AlpsGeneticAlgorithmDefaults.AgingScheme,
            MatingPoolRange = matingPoolRange,
            AgeInheritance = ageInheritance,
            MaximumGenerations = maximumGenerations,
            MutationRate = mutationRate,
            Elites = elites ?? AlpsGeneticAlgorithmDefaults.Elites
        };
    }
}
