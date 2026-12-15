using System.Runtime.ExceptionServices;
using HEAL.HeuristicLib.Algorithms.AutoEC;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using MetaOptimizationGenotype = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector>;
using MetaOptimizationProblem = HEAL.HeuristicLib.Problems.IProblem<HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector>, HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVectorSearchSpace>>;
using MetaOptimizationSearchSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVectorSearchSpace>;

namespace HEAL.HeuristicLib.Algorithms;

public record DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>
    : IterativeAlgorithm<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, TCandidate, TSearchSpace, TProblem, TSearchState>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
    where TSearchState : PopulationState<TCandidate>
    where TAlgorithm : IAlgorithm<TCandidate, TSearchState>
{
    public DynamicRacingAlgorithm(MetaOptimizationSearchSpace metaSpace,
                                  IOperator<Creation, MetaOptimizationGenotype> creator,
                                  IOperator<Mutation, MetaOptimizationGenotype> mutator,
                                  IRacingStateMerger<TCandidate, TSearchState> stateMerger,
                                  Func<MetaOptimizationGenotype, TAlgorithm> algBuilder,
                                  Func<TAlgorithm, IOperator<Evaluation, TCandidate>> evaluatorSelector)
        : this(metaSpace, creator, mutator, stateMerger, (candidate, _) => algBuilder(candidate), evaluatorSelector)
    { }

    public DynamicRacingAlgorithm(MetaOptimizationSearchSpace metaSpace,
                                  IOperator<Creation, MetaOptimizationGenotype> creator,
                                  IOperator<Mutation, MetaOptimizationGenotype> mutator,
                                  Func<TSearchState[], TSearchState> stateMerger,
                                  Func<MetaOptimizationGenotype, TAlgorithm> algBuilder,
                                  Func<TAlgorithm, IOperator<Evaluation, TCandidate>> evaluatorSelector)
        : this(metaSpace, creator, mutator,
            new DelegatingRacingStateMerger<TCandidate, TSearchState>((states, _) => stateMerger(states.ToArray())),
            (candidate, _) => algBuilder(candidate), evaluatorSelector)
    { }

    public DynamicRacingAlgorithm(MetaOptimizationSearchSpace metaSpace,
                                  IOperator<Creation, MetaOptimizationGenotype> creator,
                                  IOperator<Mutation, MetaOptimizationGenotype> mutator,
                                  IRacingStateMerger<TCandidate, TSearchState> stateMerger,
                                  Func<MetaOptimizationGenotype, TAlgorithm?, TAlgorithm> algBuilder,
                                  Func<TAlgorithm, IOperator<Evaluation, TCandidate>> evaluatorSelector)
    {
        MetaSpace = metaSpace;
        Creator = creator;
        Mutator = mutator;
        StateMerger = stateMerger;
        AlgBuilder = algBuilder;
        EvaluatorSelector = evaluatorSelector;
        EmptyMetaOptProblem = new EmptyMetaOptProblem(MetaSpace);
    }

    public IRacingStateMerger<TCandidate, TSearchState> StateMerger { get; init; }
    public IOperator<Creation, MetaOptimizationGenotype> Creator { get; init; }
    public IOperator<Mutation, MetaOptimizationGenotype> Mutator { get; init; }
    private MetaOptimizationSearchSpace MetaSpace { get; }
    private EmptyMetaOptProblem EmptyMetaOptProblem { get; }
    public Func<MetaOptimizationGenotype, TAlgorithm?, TAlgorithm> AlgBuilder { get; init; }
    public Func<TAlgorithm, IOperator<Evaluation, TCandidate>> EvaluatorSelector { get; init; }
    public required int NoRacers { get; init; } = 2;
    public double HallOfFameStrength { get; init; } = 0.1;
    public double EarlyTerminationStrength { get; init; } = 0.1;
    public int MinimumModelObservationCount { get; init; } = 10;
    public int ModelObservationInterval { get; init; } = 100;
    public Func<ObjectiveVector, double> ObjectiveValueSelector { get; init; } = static objectiveVector => objectiveVector[0];

    public Func<IDynamicRacingQualityTraceSink<TCandidate>?>? QualityTraceSinkFactory { get; init; }
    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, Func<IDynamicRacingQualityTraceSink<TCandidate>?>?> QualityTraceSinkFactoryParameter { get; } =
        new(nameof(QualityTraceSinkFactory), static algorithm => algorithm.QualityTraceSinkFactory, static (algorithm, value) => algorithm with { QualityTraceSinkFactory = value });

    private readonly int burnInEpochs;

    public int BurnInEpochs
    {
        get => burnInEpochs;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            burnInEpochs = value;
        }
    }

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, IRacingStateMerger<TCandidate, TSearchState>> StateMergerParameter { get; } =
        new(nameof(StateMerger), static algorithm => algorithm.StateMerger, static (algorithm, value) => algorithm with { StateMerger = value });

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, IOperator<Creation, MetaOptimizationGenotype>> CreatorParameter { get; } =
        new(nameof(Creator), static algorithm => algorithm.Creator, static (algorithm, value) => algorithm with { Creator = value })
        {
            ChildExecution = static _ => ExecutionSignature.For<MetaOptimizationSearchSpace, MetaOptimizationProblem, ISearchState>(),
            ChildSearchSpace = static (algorithm, _) => TypedSearchSpace.Of(algorithm.MetaSpace)
        };

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, IOperator<Mutation, MetaOptimizationGenotype>> MutatorParameter { get; } =
        new(nameof(Mutator), static algorithm => algorithm.Mutator, static (algorithm, value) => algorithm with { Mutator = value })
        {
            ChildExecution = static _ => ExecutionSignature.For<MetaOptimizationSearchSpace, MetaOptimizationProblem, ISearchState>(),
            ChildSearchSpace = static (algorithm, _) => TypedSearchSpace.Of(algorithm.MetaSpace)
        };

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, Func<MetaOptimizationGenotype, TAlgorithm?, TAlgorithm>> AlgBuilderParameter { get; } =
        new(nameof(AlgBuilder), static algorithm => algorithm.AlgBuilder, static (algorithm, value) => algorithm with { AlgBuilder = value });

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, Func<TAlgorithm, IOperator<Evaluation, TCandidate>>> EvaluatorSelectorParameter { get; } =
        new(nameof(EvaluatorSelector), static algorithm => algorithm.EvaluatorSelector, static (algorithm, value) => algorithm with { EvaluatorSelector = value });

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, int> NoRacersParameter { get; } =
        new(nameof(NoRacers), static algorithm => algorithm.NoRacers, static (algorithm, value) => algorithm with { NoRacers = value });

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, double> HallOfFameStrengthParameter { get; } =
        new(nameof(HallOfFameStrength), static algorithm => algorithm.HallOfFameStrength, static (algorithm, value) => algorithm with { HallOfFameStrength = value });

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, double> EarlyTerminationStrengthParameter { get; } =
        new(nameof(EarlyTerminationStrength), static algorithm => algorithm.EarlyTerminationStrength, static (algorithm, value) => algorithm with { EarlyTerminationStrength = value });

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, int> MinimumModelObservationCountParameter { get; } =
        new(nameof(MinimumModelObservationCount), static algorithm => algorithm.MinimumModelObservationCount, static (algorithm, value) => algorithm with { MinimumModelObservationCount = value });

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, int> ModelObservationIntervalParameter { get; } =
        new(nameof(ModelObservationInterval), static algorithm => algorithm.ModelObservationInterval, static (algorithm, value) => algorithm with { ModelObservationInterval = value });

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, Func<ObjectiveVector, double>> ObjectiveValueSelectorParameter { get; } =
        new(nameof(ObjectiveValueSelector), static algorithm => algorithm.ObjectiveValueSelector, static (algorithm, value) => algorithm with { ObjectiveValueSelector = value });

    public static Parameter<DynamicRacingAlgorithm<TCandidate, TSearchSpace, TProblem, TSearchState, TAlgorithm>, int> BurnInEpochsParameter { get; } =
        new(nameof(BurnInEpochs), static algorithm => algorithm.BurnInEpochs, static (algorithm, value) => algorithm with { BurnInEpochs = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [StateMergerParameter, CreatorParameter, MutatorParameter, AlgBuilderParameter, EvaluatorSelectorParameter, NoRacersParameter, HallOfFameStrengthParameter, EarlyTerminationStrengthParameter, MinimumModelObservationCountParameter, ModelObservationIntervalParameter, ObjectiveValueSelectorParameter, BurnInEpochsParameter, QualityTraceSinkFactoryParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <summary>Requires the problem's total order, by which the racers' best objective vectors are compared.</summary>
    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireTotalOrder();
    }

    /// <remarks>
    /// A bound algorithm: unlike the general-purpose ones it reads the problem itself, requiring a
    /// <see cref="DynamicProblem{TSelf, TCandidate, TSearchSpace}"/>, so it names the search space and problem it is
    /// written for and the base reconciles them with the run's.
    /// </remarks>
    protected override IterativeAlgorithmExecutor<TSearchState> CreateExecutor(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        var interceptor = scope.ResolveOptional(Interceptor);
        var creator = scope.Resolve<MetaOptimizationGenotype, MetaOptimizationSearchSpace, MetaOptimizationProblem>(Creator, EmptyMetaOptProblem);
        var mutator = scope.Resolve<MetaOptimizationGenotype, MetaOptimizationSearchSpace, MetaOptimizationProblem>(Mutator, EmptyMetaOptProblem);
        return new Executor(scope, interceptor, creator, mutator, StateMerger, AlgBuilder,
            EvaluatorSelector, NoRacers, HallOfFameStrength, EarlyTerminationStrength, BurnInEpochs, MinimumModelObservationCount,
            ModelObservationInterval, ObjectiveValueSelector, scope.Problem, QualityTraceSinkFactory?.Invoke());
    }

    private sealed class Executor(
        ResolutionScope scope,
        IInterceptionExecutor<TSearchState>? interceptor,
        ICreationExecutor<MetaOptimizationGenotype> creator,
        IMutationExecutor<MetaOptimizationGenotype> mutator,
        IRacingStateMerger<TCandidate, TSearchState> stateMerger,
        Func<MetaOptimizationGenotype, TAlgorithm?, TAlgorithm> algorithmBuilder,
        Func<TAlgorithm, IOperator<Evaluation, TCandidate>> evaluatorSelector,
        int noRacers,
        double hallOfFameStrength,
        double earlyTerminationStrength,
        int burnInEpochs,
        int minimumModelObservationCount,
        int modelObservationInterval,
        Func<ObjectiveVector, double> objectiveValueSelector,
        TProblem problem,
        IDynamicRacingQualityTraceSink<TCandidate>? qualityTraceSink)
        : IterativeAlgorithmExecutor<TSearchState>(interceptor)
    {
        private readonly Dictionary<string, HallOfFameEntry> hallOfFame = [];
        private MetaOptimizationGenotype? incumbent;
        private TAlgorithm? incumbentAlgorithm;
        private Entry? incumbentEntry;
        private long completedRaces;
        private long completedEpochs;

        protected override TSearchState ExecuteStep(TSearchState? previousState, IRandomNumberGenerator random)
        {
            incumbent ??= creator.Create(1, random.Fork(nameof(Creator)))[0];
            if (completedEpochs < burnInEpochs)
                return ExecuteBurnInStep(previousState, random);

            var entries = new List<Entry>(noRacers);
            Exception? failure = null;
            TSearchState? nextState = null;
            try
            {
                entries.Add(GetIncumbent(previousState, random.Fork("Contender").Fork(0)));
                for (var i = 1; i < noRacers; i++)
                {
                    var challengerRandom = random.Fork("Challenger").Fork(i);
                    var revived = TryReviveFromHallOfFame(incumbent, challengerRandom);
                    var challenger = revived ?? mutator.Mutate([incumbent], challengerRandom)[0];
                    entries.Add(CreateEntry(challenger, entries[0].Algorithm, previousState, random.Fork("Contender").Fork(i),
                        entries[0].Scope.CreateForkedScope(), i,
                        revived is null ? DynamicRacingConfigurationOrigin.Mutation : DynamicRacingConfigurationOrigin.HallOfFame));
                }

                var epoch = problem.CurrentEpoch;
                while (problem.CurrentEpoch == epoch)
                {
                    var lowest = entries.MinBy(x => x.UsedCount);
                    _ = lowest!.MakeMove(problem, scope.CancellationToken);
                    if (CanTerminateRace(entries))
                        break;
                }

                var winner = SelectWinner(entries, problem.Objective);
                incumbent = entries[winner].Candidate;
                incumbentAlgorithm = entries[winner].Algorithm;
                incumbentEntry = entries[winner];
                qualityTraceSink?.AddRace(new DynamicRacingRaceSummary(completedRaces, epoch,
                    problem.CurrentEpoch != epoch ? DynamicRacingRaceTerminationReason.EpochChange : DynamicRacingRaceTerminationReason.EarlyTermination,
                    winner, new(RealVector.Create(incumbent.Part1), IntegerVector.Create(incumbent.Part2)), problem.TotalEvaluations));
                completedRaces++;
                completedEpochs++;
                RecordSuccess(incumbent);

                nextState = stateMerger.Merge(entries.Select(x => x.LastState!).ToArray(), problem.Objective);
            }
            catch (Exception exception)
            {
                failure = exception;
            }

            List<Exception> cleanupFailures = [];
            foreach (var entry in entries)
            {
                try
                {
                    entry.Dispose();
                }
                catch (Exception exception)
                {
                    cleanupFailures.Add(exception);
                }
            }
            if (cleanupFailures.Count > 0)
            {
                if (failure is not null)
                    cleanupFailures.Insert(0, failure);
                throw new AggregateException("Failed to dispose racing contenders.", cleanupFailures);
            }
            if (failure is not null)
                ExceptionDispatchInfo.Capture(failure).Throw();
            return nextState!;
        }

        private TSearchState ExecuteBurnInStep(TSearchState? previousState, IRandomNumberGenerator random)
        {
            using var entry = GetIncumbent(previousState, random.Fork("Contender").Fork(0));
            incumbentEntry = entry;
            var epoch = problem.CurrentEpoch;
            while (problem.CurrentEpoch == epoch)
                _ = entry.MakeMove(problem, scope.CancellationToken);

            incumbentAlgorithm = entry.Algorithm;
            completedEpochs++;
            return entry.LastState!;
        }

        private static int SelectWinner(IReadOnlyList<Entry> entries, ObjectiveDirections objective)
        {
            var winner = -1;
            ObjectiveVector? winnerObjectiveVector = null;
            var comparer = objective.GetRequiredTotalOrder();
            for (var i = 0; i < entries.Count; i++)
            {
                var objectiveVector = entries[i].CurrentBestObjectiveVector;
                if (objectiveVector is null)
                    continue;

                if (winnerObjectiveVector is not null && comparer.Compare(objectiveVector, winnerObjectiveVector) >= 0)
                    continue;

                winner = i;
                winnerObjectiveVector = objectiveVector;
            }

            if (winner < 0)
                throw new InvalidOperationException("Race cannot select a winner before any contender observed a fresh objective vector.");

            return winner;
        }

        private bool CanTerminateRace(IReadOnlyList<Entry> entries)
        {
            if (earlyTerminationStrength <= 0)
                return false;

            // Early termination projects a contender forward to the end of the epoch, so it needs a schedule that
            // measures epochs in the same evaluations the projection is made in.
            if (problem.EpochSchedule is not EvaluationCountSchedule { EvaluationsPerEpoch: var predictionHorizon })
                return false;

            var bestIndex = SelectWinner(entries, problem.Objective);
            var best = entries[bestIndex];
            var requiredEvaluationCount = predictionHorizon * earlyTerminationStrength;
            return entries.Where((_, index) => index != bestIndex)
                .All(contender => CanTerminateContender(best, contender, requiredEvaluationCount, predictionHorizon, problem.Objective));
        }

        private bool CanTerminateContender(Entry best, Entry contender, double requiredEvaluationCount, double predictionHorizon, ObjectiveDirections objective)
        {
            if (best.CurrentBestObjectiveValue is not { } bestValue || contender.CurrentBestObjectiveValue is not { } contenderValue)
                return false;

            return IsBetter(bestValue, contenderValue, objective)
                   && best.ModelObservationCount > minimumModelObservationCount
                   && contender.ModelObservationCount > minimumModelObservationCount
                   && best.UsedCount > requiredEvaluationCount / 2
                   && contender.UsedCount > requiredEvaluationCount / 2
                   && IsBetter(best.PredictObjectiveValue(predictionHorizon), contender.PredictObjectiveValue(predictionHorizon), objective, Math.Abs(bestValue - contenderValue) / 2);
        }

        private static bool IsBetter(double left, double right, ObjectiveDirections objective, double noise = 0)
        {
            if (objective.Directions[0] == ObjectiveDirection.Minimize)
                (left, right) = (right, left);

            if (noise < 0)
                noise = 0;

            return left - right > noise;
        }

        private Entry GetIncumbent(TSearchState? initialState, IRandomNumberGenerator random)
        {
            if (incumbentEntry is null)
                return CreateEntry(incumbent!, incumbentAlgorithm, initialState, random);
            incumbentEntry.Restart(initialState, problem, scope.CancellationToken, completedRaces, 0, DynamicRacingConfigurationOrigin.Incumbent);
            return incumbentEntry;
        }

        private Entry CreateEntry(MetaOptimizationGenotype candidate, TAlgorithm? sourceAlgorithm, TSearchState? initialState,
            IRandomNumberGenerator random, ResolutionScope? entryScope = null, int contenderIndex = 0,
            DynamicRacingConfigurationOrigin origin = DynamicRacingConfigurationOrigin.Incumbent)
        {
            var algorithm = algorithmBuilder(candidate, sourceAlgorithm);
            return new Entry(algorithm, evaluatorSelector(algorithm), candidate, problem, random, initialState,
                scope.CancellationToken, entryScope ?? scope.CreateChildScope(), modelObservationInterval, objectiveValueSelector,
                qualityTraceSink, completedRaces, contenderIndex, origin);
        }

        private MetaOptimizationGenotype CreateChallenger(MetaOptimizationGenotype currentIncumbent, IRandomNumberGenerator random) =>
            TryReviveFromHallOfFame(currentIncumbent, random) ?? mutator.Mutate([currentIncumbent], random)[0];

        private MetaOptimizationGenotype? TryReviveFromHallOfFame(MetaOptimizationGenotype currentIncumbent, IRandomNumberGenerator random)
        {
            if (hallOfFame.Count < 2 || hallOfFameStrength <= 0 || random.NextDouble() >= hallOfFameStrength)
                return null;

            var incumbentKey = CreateKey(currentIncumbent);
            var candidates = hallOfFame.Values.Where(entry => entry.Key != incumbentKey).ToArray();
            if (candidates.Length == 0)
                return null;

            var totalWeight = candidates.Sum(entry => entry.SuccessCount);
            var selectedWeight = random.NextDouble() * totalWeight;
            foreach (var entry in candidates)
            {
                selectedWeight -= entry.SuccessCount;
                if (selectedWeight <= 0)
                    return Copy(entry.Candidate);
            }

            return Copy(candidates[^1].Candidate);
        }

        private void RecordSuccess(MetaOptimizationGenotype candidate)
        {
            var key = CreateKey(candidate);
            if (hallOfFame.TryGetValue(key, out var entry))
            {
                entry.SuccessCount++;
                entry.LastWinRace = completedRaces;
                return;
            }

            hallOfFame.Add(key, new HallOfFameEntry(key, Copy(candidate), completedRaces));
        }

        private static MetaOptimizationGenotype Copy(MetaOptimizationGenotype candidate) =>
            new(RealVector.Create(candidate.Part1), IntegerVector.Create(candidate.Part2));

        private static string CreateKey(MetaOptimizationGenotype candidate)
        {
            var realKey = string.Join(",", candidate.Part1.Select(BitConverter.DoubleToInt64Bits));
            var integerKey = string.Join(",", candidate.Part2);
            return $"{realKey}|{integerKey}";
        }
    }

    private sealed class HallOfFameEntry(string key, MetaOptimizationGenotype candidate, long lastWinRace)
    {
        public string Key { get; } = key;
        public MetaOptimizationGenotype Candidate { get; } = candidate;
        public int SuccessCount { get; set; } = 1;
        public long LastWinRace { get; set; } = lastWinRace;
    }

    private sealed class Entry : IDisposable
    {
        private PerformanceTrackingEvaluatorObserver performanceObserver;
        private readonly int observationInterval;
        private readonly Func<ObjectiveVector, double> objectiveSelector;
        private readonly IDynamicRacingQualityTraceSink<TCandidate>? qualityTraceSink;
        private long race;
        private int contenderIndex;
        private DynamicRacingConfigurationOrigin origin;
        // The contender with its evaluator observed by this entry's tracker, ending an iteration of the problem at each of
        // its states, so the race's epoch also ends under UpdatePolicy.AfterEachIteration. A builder that applies the
        // updates itself changes nothing, because a second wrapper finds no update pending. The graph is built once, so a
        // restart resolves the same graph and the tracker spans restarts; it is never persisted or handed out.
        private readonly IAlgorithm<TCandidate, TSearchState> tracked;
        private readonly IRandomNumberGenerator random;
        private int startedRuns;
        private IEnumerator<TSearchState>? running;

        public Entry(TAlgorithm algorithm, IOperator<Evaluation, TCandidate> evaluator, MetaOptimizationGenotype candidate, TProblem problem, IRandomNumberGenerator random,
                     TSearchState? initialState, CancellationToken ct, ResolutionScope parentRegistry, int modelObservationInterval, Func<ObjectiveVector, double> objectiveValueSelector,
                     IDynamicRacingQualityTraceSink<TCandidate>? qualityTraceSink, long race, int contenderIndex, DynamicRacingConfigurationOrigin origin)
        {
            Algorithm = algorithm;
            Scope = parentRegistry;
            observationInterval = modelObservationInterval;
            objectiveSelector = objectiveValueSelector;
            this.qualityTraceSink = qualityTraceSink;
            this.race = race;
            this.contenderIndex = contenderIndex;
            this.origin = origin;
            performanceObserver = new PerformanceTrackingEvaluatorObserver(modelObservationInterval, objectiveValueSelector);
            tracked = ((IAlgorithm<TCandidate, TSearchState>)algorithm).ApplyingIterationUpdates()
                .Substitute(evaluator.Invocations.Observing(AfterEvaluation));
            Candidate = candidate;
            LastState = initialState;
            this.random = random;
            running = CreateEnumerator(problem, initialState, ct);
        }

        public MetaOptimizationGenotype Candidate { get; }

        /// <summary>What the builder returned, without the tracker, so a challenger built from it does not inherit the tracking.</summary>
        public TAlgorithm Algorithm { get; }
        public ResolutionScope Scope { get; }
        public TSearchState? LastState { get; private set; }
        public int UsedCount => performanceObserver.EvaluatedCandidateCount;
        public ObjectiveVector? CurrentBestObjectiveVector => performanceObserver.CurrentBestObjectiveVector;
        public double? CurrentBestObjectiveValue => performanceObserver.CurrentBestObjectiveValue;
        public int ModelObservationCount => performanceObserver.ModelObservationCount;

        public double PredictObjectiveValue(double x) => performanceObserver.PredictObjectiveValue(x);

        public void Restart(TSearchState? initialState, TProblem problem, CancellationToken ct, long race, int contenderIndex, DynamicRacingConfigurationOrigin origin)
        {
            Dispose();
            this.race = race;
            this.contenderIndex = contenderIndex;
            this.origin = origin;
            performanceObserver = new(observationInterval, objectiveSelector);
            LastState = initialState;
            running = CreateEnumerator(problem, initialState, ct);
        }

        private void AfterEvaluation(EvaluationObservation<TCandidate> evaluation)
        {
            performanceObserver.AfterEvaluation(evaluation);
            if (qualityTraceSink is null || performanceObserver.CurrentBestObjectiveVector is not { } objective)
                return;
            var problem = (TProblem)evaluation.Problem;
            qualityTraceSink.Add(new DynamicRacingQualityTracePoint<TCandidate>(race, problem.CurrentEpoch, contenderIndex,
                contenderIndex == 0, origin, new(RealVector.Create(Candidate.Part1), IntegerVector.Create(Candidate.Part2)),
                performanceObserver.CurrentBestCandidate!, objective, objectiveSelector(objective), problem.TotalEvaluations, UsedCount));
        }

        public TSearchState MakeMove(TProblem problem, CancellationToken ct)
        {
            var current = running ?? throw new InvalidOperationException("Contender execution has been disposed.");
            if (!current.MoveNext())
            {
                Dispose();
                current = running = CreateEnumerator(problem, LastState, ct);
                if (!current.MoveNext())
                    throw new InvalidOperationException("Algorithm cannot start or resume execution");
            }

            LastState = current.Current;
            return LastState;
        }

        public void Dispose()
        {
            var current = running;
            running = null;
            current?.Dispose();
        }

        // A retained entry keeps its executor scope across races and restarts. Each iterator gets a separate random stream.
        private IEnumerator<TSearchState> CreateEnumerator(TProblem problem, TSearchState? initialState, CancellationToken ct)
        {
            var executor = Scope.Resolve<TCandidate, TSearchSpace, TProblem, TSearchState>(tracked, problem);
            return executor.RunStreamingAsync(random.Fork(startedRuns++), initialState, ct).ToBlockingEnumerable(ct).GetEnumerator();
        }
    }

    /// <summary>Tracks one contender's evaluations, without affecting sibling contenders.</summary>
    private sealed class PerformanceTrackingEvaluatorObserver
    {
        private readonly int modelObservationInterval;
        private readonly Func<ObjectiveVector, double> objectiveValueSelector;
        private int nextModelObservationAt;

        public PerformanceTrackingEvaluatorObserver(int modelObservationInterval, Func<ObjectiveVector, double> objectiveValueSelector)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(modelObservationInterval);
            this.modelObservationInterval = modelObservationInterval;
            this.objectiveValueSelector = objectiveValueSelector;
            nextModelObservationAt = modelObservationInterval;
        }

        public int EvaluatedCandidateCount { get; private set; }
        public TCandidate? CurrentBestCandidate { get; private set; }
        public ObjectiveVector? CurrentBestObjectiveVector { get; private set; }
        public double? CurrentBestObjectiveValue { get; private set; }
        public int ModelObservationCount => CurveModel.ObservationCount;
        public OnlineWeibullCurveModel CurveModel { get; } = new();

        public void AfterEvaluation(EvaluationObservation<TCandidate> evaluation)
        {
            var objectiveVectors = evaluation.ObjectiveVectors;
            EvaluatedCandidateCount += evaluation.Candidates.Count;
            if (objectiveVectors.Count == 0)
                return;

            var comparer = evaluation.Problem.Objective.GetRequiredTotalOrder();
            var bestIndex = Enumerable.Range(0, objectiveVectors.Count).MinBy(index => objectiveVectors[index], comparer);
            var batchBest = objectiveVectors[bestIndex];
            if (CurrentBestObjectiveVector is null || comparer.Compare(batchBest, CurrentBestObjectiveVector) < 0)
            {
                CurrentBestObjectiveVector = batchBest;
                CurrentBestCandidate = evaluation.Candidates[bestIndex];
            }

            CurrentBestObjectiveValue = objectiveValueSelector(CurrentBestObjectiveVector);
            RecordModelObservationIfDue();
        }

        public double PredictObjectiveValue(double x) => CurveModel.Predict(x);

        private void RecordModelObservationIfDue()
        {
            if (EvaluatedCandidateCount < nextModelObservationAt || CurrentBestObjectiveVector is not { } currentBest)
                return;

            var objectiveValue = objectiveValueSelector(currentBest);
            if (double.IsFinite(objectiveValue))
                CurveModel.AddObservation(EvaluatedCandidateCount, objectiveValue);

            do
            {
                nextModelObservationAt += modelObservationInterval;
            } while (nextModelObservationAt <= EvaluatedCandidateCount);
        }
    }
}
