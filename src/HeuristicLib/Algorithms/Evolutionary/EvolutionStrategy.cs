using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Evolutionary;

public enum EvolutionStrategyType
{
    Comma,
    Plus
}

/// <summary>
/// Evolves a population by mutating selected parents and keeping the best candidates (evolution strategy, ES).
/// </summary>
[Configuration("EvolutionStrategy")]
public record EvolutionStrategy<TCandidate>
    : IterativeAlgorithm<EvolutionStrategy<TCandidate>, TCandidate, PopulationState<TCandidate>>
{
    /// <summary>
    /// Gets the number of parents μ: the size of the initial population and the number of candidates that survive each
    /// generation. The expected value is positive.
    /// </summary>
    /// <remarks>Validation rejects zero or less, which leaves no population to evolve.</remarks>
    public int PopulationSize { get; init; } = EvolutionStrategyDefaults.PopulationSize;

    /// <summary>
    /// Gets the number of offspring λ produced each generation. An integer is an exact count. A fraction is a multiple of
    /// <see cref="PopulationSize"/>, rounded up, so <c>7.0</c> produces seven offspring per parent. Both are expected to be
    /// positive, and to give more offspring than <see cref="PopulationSize"/> for the comma strategy.
    /// </summary>
    /// <remarks>
    /// Comma selection as described by Beyer and Schwefel (2002), Evolution Strategies – A Comprehensive Introduction,
    /// Natural Computing 1(1), selects the survivors among more offspring than survivors. With fewer offspring than
    /// <see cref="PopulationSize"/>, the comma strategy keeps all offspring, so the population shrinks to
    /// the number of offspring. With exactly as many, it keeps all offspring regardless of their quality.
    /// <para>
    /// <see cref="CountOrFraction.ToCount"/> describes the rounding, by which a positive fraction produces at least one
    /// offspring. Validation rejects a value at most zero and <c>NaN</c>, which leave no offspring to select survivors
    /// from, and an infinite one.
    /// </para>
    /// </remarks>
    public CountOrFraction NumberOfOffspring { get; init; } = EvolutionStrategyDefaults.NumberOfOffspring;

    /// <summary>
    /// Which candidates can survive a generation: only the offspring with <see cref="EvolutionStrategyType.Comma"/>, or
    /// the parents too with <see cref="EvolutionStrategyType.Plus"/>.
    /// </summary>
    public EvolutionStrategyType Strategy { get; init; } = EvolutionStrategyDefaults.Strategy;

    /// <summary>Creates the initial population.</summary>
    public required IOperator<Creation, TCandidate> Creator { get; init; }

    /// <summary>Mutates every offspring.</summary>
    public required IOperator<Mutation, TCandidate> Mutator { get; init; }

    /// <summary>
    /// Gets the scale the strategy adapts after each generation by the 1/5th success rule, or <see langword="null"/>
    /// to adapt none. Link it to the mutator's mutation strength to control the step size.
    /// </summary>
    /// <remarks>
    /// The rule was proposed by Rechenberg (1973), Evolutionsstrategie: Optimierung technischer Systeme nach Prinzipien
    /// der biologischen Evolution, Frommann-Holzboog, and is described by Beyer and Schwefel (2002), Evolution
    /// Strategies – A Comprehensive Introduction, Natural Computing 1(1), Section 4.1.2: the scale grows when
    /// more than one fifth of the mutations succeed, shrinks when fewer do and stays when exactly one fifth do. A child
    /// succeeds when it dominates the parent it was produced from, or the first parent of its pair when
    /// <see cref="Crossover"/> is set. The success rate is taken over the children of one generation, and the scale is
    /// multiplied or divided by 1.5.
    /// <para>
    /// This differs from the source in three ways. The source describes the rule for the (1 + 1)-ES and notes that other
    /// strategies have different optimal success rates. It estimates the success rate over a number of generations G,
    /// such as the search space dimension, rather than over one. For G equal to the dimension, it cites Schwefel's
    /// recommended update factor 0.85 ≤ a &lt; 1, a gentler change than the factor 1/1.5 ≈ 0.67 used here.
    /// </para>
    /// </remarks>
    public ScaleAdaptation? MutationStrengthAdaptation { get; init; }

    /// <summary>
    /// Combines two selected parents into each offspring before its mutation, or <see langword="null"/> to mutate copies of
    /// single parents.
    /// </summary>
    public IOperator<Crossover, TCandidate>? Crossover { get; init; }

    /// <summary>Evaluates the initial population and the offspring.</summary>
    public IOperator<Evaluation, TCandidate> Evaluator { get; init; } = EvolutionStrategyDefaults.Evaluator<TCandidate>();

    /// <summary>
    /// When due, reevaluate retained candidates before using them in this step. <see langword="null"/>
    /// disables reevaluation.
    /// </summary>
    /// <remarks>
    /// With comma selection, random parent selection and no mutation strength adaptation, no decision uses the
    /// refreshed parent scores. Reevaluation still consumes evaluations.
    /// </remarks>
    public ITrigger? Reevaluation { get; init; }

    /// <summary>Selects the parents of the offspring.</summary>
    public IOperator<Selection, TCandidate> Selector { get; init; } = EvolutionStrategyDefaults.Selector<TCandidate>();

    /// <summary>
    /// Refines the initial population and the offspring before they are evaluated, or <see langword="null"/> for no
    /// refinement.
    /// </summary>
    public IOperator<Refinement, TCandidate>? Refiner { get; init; }
    /// <summary>
    /// Gets the generation limit, or <see langword="null"/> for no limit. The expected value is positive.
    /// </summary>
    /// <remarks>A nonpositive limit completes before the first generation is produced.</remarks>
    public int? MaximumGenerations { get; init; } = EvolutionStrategyDefaults.MaximumGenerations;

    public static Parameter<EvolutionStrategy<TCandidate>, int> PopulationSizeParameter { get; } =
        new(nameof(PopulationSize), static algorithm => algorithm.PopulationSize, static (algorithm, value) => algorithm with { PopulationSize = value });

    public static Parameter<EvolutionStrategy<TCandidate>, CountOrFraction> NumberOfOffspringParameter { get; } =
        new(nameof(NumberOfOffspring), static algorithm => algorithm.NumberOfOffspring, static (algorithm, value) => algorithm with { NumberOfOffspring = value });

    public static Parameter<EvolutionStrategy<TCandidate>, EvolutionStrategyType> StrategyParameter { get; } =
        new(nameof(Strategy), static algorithm => algorithm.Strategy, static (algorithm, value) => algorithm with { Strategy = value });

    public static Parameter<EvolutionStrategy<TCandidate>, IOperator<Creation, TCandidate>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value });

    public static Parameter<EvolutionStrategy<TCandidate>, IOperator<Mutation, TCandidate>> MutatorParameter { get; } =
        new(nameof(Mutator), static algorithm => algorithm.Mutator, static (algorithm, value) => algorithm with { Mutator = value });

    public static Parameter<EvolutionStrategy<TCandidate>, ScaleAdaptation?> MutationStrengthAdaptationParameter { get; } =
        new(nameof(MutationStrengthAdaptation), static algorithm => algorithm.MutationStrengthAdaptation, static (algorithm, value) => algorithm with { MutationStrengthAdaptation = value });

    public static Parameter<EvolutionStrategy<TCandidate>, IOperator<Crossover, TCandidate>?> CrossoverParameter { get; } =
        new(nameof(Crossover), static algorithm => algorithm.Crossover, static (algorithm, value) => algorithm with { Crossover = value });

    public static Parameter<EvolutionStrategy<TCandidate>, ITrigger?> ReevaluationParameter { get; } =
        new(nameof(Reevaluation), static algorithm => algorithm.Reevaluation, static (algorithm, value) => algorithm with { Reevaluation = value });

    public static Parameter<EvolutionStrategy<TCandidate>, IOperator<Evaluation, TCandidate>> EvaluatorParameter { get; } =
        new(nameof(Evaluator), static algorithm => algorithm.Evaluator, static (algorithm, value) => algorithm with { Evaluator = value });

    public static Parameter<EvolutionStrategy<TCandidate>, IOperator<Selection, TCandidate>> SelectorParameter { get; } =
        new(nameof(Selector), static algorithm => algorithm.Selector, static (algorithm, value) => algorithm with { Selector = value });

    public static Parameter<EvolutionStrategy<TCandidate>, IOperator<Refinement, TCandidate>?> RefinerParameter { get; } =
        new(nameof(Refiner), static algorithm => algorithm.Refiner, static (algorithm, value) => algorithm with { Refiner = value });

    public static Parameter<EvolutionStrategy<TCandidate>, int?> MaximumGenerationsParameter { get; } =
        new(nameof(MaximumGenerations), static algorithm => algorithm.MaximumGenerations, static (algorithm, value) => algorithm with { MaximumGenerations = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [PopulationSizeParameter, NumberOfOffspringParameter, StrategyParameter, CreatorParameter, MutatorParameter, MutationStrengthAdaptationParameter, CrossoverParameter, EvaluatorParameter, ReevaluationParameter, SelectorParameter, RefinerParameter, MaximumGenerationsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(PopulationSize > 0, PopulationSizeParameter, "must be positive");
        context.Require(NumberOfOffspring.ToCount(referenceCount: 1) > 0, NumberOfOffspringParameter, "must be positive");
        context.Require(NumberOfOffspring.Fraction is not double.PositiveInfinity, NumberOfOffspringParameter, "must be finite");
        context.RequireTotalOrder();
    }

    protected override IterativeAlgorithmExecutor<PopulationState<TCandidate>> CreateExecutor<TSearchSpace, TProblem>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, PopulationState<TCandidate>> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var evaluator = scope.Resolve(Evaluator);
        var reevaluation = Reevaluation is null ? null : scope.CreateChildScope().Resolve(Reevaluation);
        var creator = scope.Resolve(Creator);
        var mutator = scope.Resolve(Mutator);
        var adaptation = scope.ResolveOptional(MutationStrengthAdaptation);
        var selector = scope.Resolve(Selector);
        var crossover = scope.ResolveOptional(Crossover);
        var refiner = scope.ResolveOptional(Refiner);
        return new Executor(interceptor, evaluator, reevaluation, creator, mutator, adaptation, selector, crossover, refiner,
            PopulationSize, NumberOfOffspring.ToCount(PopulationSize), Strategy, MaximumGenerations, scope.Problem);
    }

    private sealed class Executor(
        IInterceptionExecutor<PopulationState<TCandidate>>? interceptor,
        IEvaluationExecutor<TCandidate> evaluator,
        ITriggerExecutor? reevaluation,
        ICreationExecutor<TCandidate> creator,
        IMutationExecutor<TCandidate> mutator,
        AdaptedScale? adaptation,
        ISelectionExecutor<TCandidate> selector,
        ICrossoverExecutor<TCandidate>? crossover,
        IRefinementExecutor<TCandidate>? refiner,
        int populationSize,
        int numberOfOffspring,
        EvolutionStrategyType strategy,
        int? maximumGenerations, IProblem problem)
        : IterativeAlgorithmExecutor<PopulationState<TCandidate>>(interceptor)
    {
        protected override bool HasCompleted(int yieldedStateCount, PopulationState<TCandidate>? previousState) =>
            yieldedStateCount >= maximumGenerations;

        protected override PopulationState<TCandidate> ExecuteStep(PopulationState<TCandidate>? previousState, IRandomNumberGenerator random)
        {
            if (previousState is null)
            {
                var initialPopulation = creator.Create(populationSize, random.Fork(nameof(Creator)));
                if (refiner is not null)
                {
                    initialPopulation = refiner.Refine(initialPopulation, random.Fork(nameof(Refiner)));
                }

                var objectiveVectors = evaluator.Evaluate(initialPopulation, random.Fork(nameof(Evaluator)));
                return Population.From(initialPopulation.ToEvaluated(objectiveVectors)).ToPopulationState();
            }

            IReadOnlyList<EvaluatedCandidate<TCandidate>> oldPopulation = previousState.Population.EvaluatedCandidates;
            if (reevaluation?.IsDue() == true)
            {
                var candidates = previousState.Population.Candidates;
                oldPopulation = candidates.ToEvaluated(evaluator.Evaluate(candidates, random.Fork(nameof(Reevaluation))));
            }

            IReadOnlyList<TCandidate> parents;
            IReadOnlyList<ObjectiveVector> parentQualities;

            if (crossover is null)
            {
                var parentSolutions = selector.Select(oldPopulation, numberOfOffspring, random.Fork(nameof(Selector)));
                parents = parentSolutions.Select(x => x.Candidate).ToArray();
                parentQualities = parentSolutions.Select(x => x.ObjectiveVector).ToArray();
            }
            else
            {
                var parentSolutions = selector.Select(oldPopulation, numberOfOffspring * 2, random.Fork(nameof(Selector)));
                parents = crossover.Cross(parentSolutions.ToParents(), random.Fork(nameof(Crossover)));
                parentQualities = parentSolutions.Where((_, i) => i % 2 == 0).Select(x => x.ObjectiveVector).ToArray();
            }

            var children = mutator.Mutate(parents, random.Fork(nameof(Mutator)));
            if (refiner is not null)
            {
                children = refiner.Refine(children, random.Fork(nameof(Refiner)));
            }

            var evaluatedChildren = children.ToEvaluated(evaluator.Evaluate(children, random.Fork(nameof(Evaluator))));

            if (adaptation is not null)
            {
                // The rate is over the parent/child pairs actually compared, which is the number of children rather
                // than the population size; the two differ whenever the strategy is configured with more or fewer
                // children than parents.
                var comparisons = Math.Min(parentQualities.Count, evaluatedChildren.Count);
                var successes = parentQualities.Zip(evaluatedChildren).Count(
                    pair => pair.Second.ObjectiveVector.CompareTo(pair.First, problem.Objective) == DominanceRelation.Dominates);
                var successRate = comparisons == 0 ? 0.0 : successes / (double)comparisons;
                adaptation.Factor *= successRate switch
                {
                    > 0.2 => 1.5,
                    < 0.2 => 1 / 1.5,
                    _ => 1
                };
            }

            var newPopulation = strategy switch
            {
                EvolutionStrategyType.Comma => BestSelector.Select(evaluatedChildren, problem.Objective, populationSize),
                EvolutionStrategyType.Plus => PlusSelectionReplacer.Replace(oldPopulation, evaluatedChildren, problem.Objective, populationSize),
                _ => throw new InvalidOperationException($"Unknown strategy {strategy}")
            };

            return Population.From(newPopulation).ToPopulationState();
        }
    }
}

public static class EvolutionStrategy
{
    /// <summary>
    /// Creates an evolution strategy for a problem, asking the problem first and its search space second for every
    /// required operator the caller does not supply.
    /// </summary>
    /// <remarks>
    /// The creator and mutator are selected independently. An explicit argument wins, followed by a problem
    /// recommendation and then a search space recommendation. The selector, evaluator and number of offspring come from
    /// <see cref="EvolutionStrategyDefaults"/> when omitted. Crossover and the other optional operators are not
    /// populated from recommendations.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static EvolutionStrategy<TCandidate> For<TProblem, TCandidate, TSearchSpace>(
        Problem<TProblem, TCandidate, TSearchSpace> problem,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = EvolutionStrategyDefaults.PopulationSize,
        CountOrFraction? numberOfOffspring = null,
        EvolutionStrategyType strategy = EvolutionStrategyDefaults.Strategy,
        int? maximumGenerations = EvolutionStrategyDefaults.MaximumGenerations,
        ITrigger? reevaluation = null,
        ScaleAdaptation? mutationStrengthAdaptation = null)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var searchSpace = problem.SearchSpace;
        var recommendations = new OperatorRecommendationResolution(problem, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(EvolutionStrategy));

        return Create(creator!, mutator!, crossover, selector, evaluator, refiner, interceptor,
            populationSize: populationSize,
            numberOfOffspring: numberOfOffspring,
            strategy: strategy,
            maximumGenerations: maximumGenerations,
            reevaluation: reevaluation,
            mutationStrengthAdaptation: mutationStrengthAdaptation);
    }

    /// <summary>
    /// Creates an evolution strategy from a search space's creator and mutator recommendations, with no problem
    /// instance.
    /// </summary>
    /// <remarks>
    /// An explicit creator or mutator wins over its search space recommendation. The selector, evaluator and number of
    /// offspring come from <see cref="EvolutionStrategyDefaults"/> when omitted. Crossover and the other optional operators
    /// are not populated from recommendations.
    /// </remarks>
    /// <exception cref="InvalidOperationException">No value or recommendation is available for one or more required operators.</exception>
    public static EvolutionStrategy<TCandidate> For<TCandidate>(
        ISearchSpace<TCandidate> searchSpace,
        IOperator<Creation, TCandidate>? creator = null,
        IOperator<Mutation, TCandidate>? mutator = null,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = EvolutionStrategyDefaults.PopulationSize,
        CountOrFraction? numberOfOffspring = null,
        EvolutionStrategyType strategy = EvolutionStrategyDefaults.Strategy,
        int? maximumGenerations = EvolutionStrategyDefaults.MaximumGenerations,
        ITrigger? reevaluation = null,
        ScaleAdaptation? mutationStrengthAdaptation = null)
    {
        var recommendations = new OperatorRecommendationResolution(problem: null, searchSpace);
        creator = recommendations.GetOrRecommend(nameof(creator), creator);
        mutator = recommendations.GetOrRecommend(nameof(mutator), mutator);
        recommendations.ThrowIfIncomplete(nameof(EvolutionStrategy));

        return Create(creator!, mutator!, crossover, selector, evaluator, refiner, interceptor,
            populationSize: populationSize,
            numberOfOffspring: numberOfOffspring,
            strategy: strategy,
            maximumGenerations: maximumGenerations,
            reevaluation: reevaluation,
            mutationStrengthAdaptation: mutationStrengthAdaptation);
    }

    /// <summary>
    /// Creates an evolution strategy from the operators it requires, inferring the candidate type from them. Every
    /// remaining member is optional and falls back to <see cref="EvolutionStrategyDefaults"/>.
    /// </summary>
    public static EvolutionStrategy<TCandidate> Create<TCandidate>(
        IOperator<Creation, TCandidate> creator,
        IOperator<Mutation, TCandidate> mutator,
        IOperator<Crossover, TCandidate>? crossover = null,
        IOperator<Selection, TCandidate>? selector = null,
        IOperator<Evaluation, TCandidate>? evaluator = null,
        IOperator<Refinement, TCandidate>? refiner = null,
        IOperator<Interception<PopulationState<TCandidate>>, TCandidate>? interceptor = null,
        int populationSize = EvolutionStrategyDefaults.PopulationSize,
        CountOrFraction? numberOfOffspring = null,
        EvolutionStrategyType strategy = EvolutionStrategyDefaults.Strategy,
        int? maximumGenerations = EvolutionStrategyDefaults.MaximumGenerations,
        ITrigger? reevaluation = null,
        ScaleAdaptation? mutationStrengthAdaptation = null)
    {
        return new()
        {
            Creator = creator,
            Mutator = mutator,
            MutationStrengthAdaptation = mutationStrengthAdaptation,
            Crossover = crossover,
            Selector = selector ?? EvolutionStrategyDefaults.Selector<TCandidate>(),
            Evaluator = evaluator ?? EvolutionStrategyDefaults.Evaluator<TCandidate>(),
            Reevaluation = reevaluation,
            Refiner = refiner,
            Interceptor = interceptor,
            PopulationSize = populationSize,
            NumberOfOffspring = numberOfOffspring ?? EvolutionStrategyDefaults.NumberOfOffspring,
            Strategy = strategy,
            MaximumGenerations = maximumGenerations
        };
    }
}
