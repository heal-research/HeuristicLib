using System.Runtime.ExceptionServices;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.DynamicProblems;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.RealVectors;
using MetaOptimizationGenotype = HEAL.HeuristicLib.CompositeCandidates.CompositeCandidate<HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.IntegerVectors.IntegerVector>;
using MetaOptimizationProblem = HEAL.HeuristicLib.IProblem<HEAL.HeuristicLib.CompositeCandidates.CompositeCandidate<HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.IntegerVectors.IntegerVector>, HEAL.HeuristicLib.CompositeCandidates.CompositeSearchSpace<HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.IntegerVectors.IntegerVector, HEAL.HeuristicLib.IntegerVectors.IntegerVectorSearchSpace>>;
using MetaOptimizationSearchSpace = HEAL.HeuristicLib.CompositeCandidates.CompositeSearchSpace<HEAL.HeuristicLib.RealVectors.RealVector, HEAL.HeuristicLib.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.IntegerVectors.IntegerVector, HEAL.HeuristicLib.IntegerVectors.IntegerVectorSearchSpace>;

namespace HEAL.HeuristicLib.MetaOptimization;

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
    // Only the constructor sets the search space, because it also builds the problem from it. So neither is a parameter.
#pragma warning disable HLib0004
    private MetaOptimizationSearchSpace MetaSpace { get; }
    private EmptyMetaOptProblem EmptyMetaOptProblem { get; }
#pragma warning restore HLib0004
    public Func<MetaOptimizationGenotype, TAlgorithm?, TAlgorithm> AlgBuilder { get; init; }
    public Func<TAlgorithm, IOperator<Evaluation, TCandidate>> EvaluatorSelector { get; init; }
    /// <summary>Gets the number of contenders in each race. The expected value is at least two.</summary>
    /// <remarks>One or less races the incumbent alone until the epoch ends, so the schedule has to end epochs.</remarks>
    public required int NoRacers { get; init; } = 2;
    /// <summary>
    /// Gets the probability that a challenger is an earlier winner instead of a mutated incumbent. The expected value
    /// is in <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// A value at most zero or <c>NaN</c> never revives a winner. A value of at least one does so whenever another
    /// winner is known.
    /// </remarks>
    public double HallOfFameStrength { get; init; } = 0.1;
    /// <summary>
    /// Gets the share of an epoch's evaluations the contenders must have used before a clear leader ends the race early.
    /// The expected value is in <c>[0, 1]</c>.
    /// </summary>
    /// <remarks>
    /// Half of the share suffices for each contender. A value at most zero or <c>NaN</c> disables early termination, as do
    /// a single contender and a schedule that does not count evaluations.
    /// </remarks>
    public double EarlyTerminationStrength { get; init; } = 0.1;
    /// <summary>
    /// Gets the number of observations a contender's model must exceed before it can end a race. The expected value is
    /// nonnegative.
    /// </summary>
    /// <remarks>A negative value sets no minimum.</remarks>
    public int MinimumModelObservationCount { get; init; } = 10;
    /// <summary>Gets the number of evaluations between two observations of a contender's model. The expected value is positive.</summary>
    /// <remarks>Validation rejects zero or less, because the next observation would never lie ahead.</remarks>
    public int ModelObservationInterval { get; init; } = 100;
    public Func<ObjectiveVector, double> ObjectiveValueSelector { get; init; } = static objectiveVector => objectiveVector[0];

    /// <summary>
    /// Gets the number of epochs the first contender runs alone before the first race. The expected value is
    /// nonnegative.
    /// </summary>
    /// <remarks>A negative value acts as zero.</remarks>
    public int BurnInEpochs { get; init; }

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

    public new static IReadOnlyList<IParameter> Parameters { get; } = [StateMergerParameter, CreatorParameter, MutatorParameter, AlgBuilderParameter, EvaluatorSelectorParameter, NoRacersParameter, HallOfFameStrengthParameter, EarlyTerminationStrengthParameter, MinimumModelObservationCountParameter, ModelObservationIntervalParameter, ObjectiveValueSelectorParameter, BurnInEpochsParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    /// <summary>
    /// Requires a positive observation interval and the problem's total order, by which the racers' best objective
    /// vectors are compared.
    /// </summary>
    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(ModelObservationInterval > 0, ModelObservationIntervalParameter, "must be positive");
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
            ModelObservationInterval, ObjectiveValueSelector, scope.Problem);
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
        TProblem problem)
        : IterativeAlgorithmExecutor<TSearchState>(interceptor)
    {
        private readonly Dictionary<string, HallOfFameEntry> hallOfFame = [];
        private MetaOptimizationGenotype? incumbent;
        private TAlgorithm? incumbentAlgorithm;
        private long completedRaces;
        private long completedEpochs;

        protected override TSearchState ExecuteStep(TSearchState? previousState, IRandomNumberGenerator random)
        {
            incumbent ??= creator.Create(1, random.Fork(nameof(Creator)))[0];
            if (completedEpochs < burnInEpochs)
                return ExecuteBurnInStep(previousState, random);

            var entries = new List<Entry>(Math.Max(noRacers, 1));
            Exception? failure = null;
            TSearchState? nextState = null;
            try
            {
                entries.Add(CreateEntry(incumbent, incumbentAlgorithm, previousState, random.Fork("Contender").Fork(0)));
                for (var i = 1; i < noRacers; i++)
                {
                    var challenger = CreateChallenger(incumbent, random.Fork("Challenger").Fork(i));
                    entries.Add(CreateEntry(challenger, entries[0].Algorithm, previousState, random.Fork("Contender").Fork(i)));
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
                completedRaces++;
                completedEpochs++;
                RecordSuccess(incumbent);

                // The epoch can end before every contender has moved. One that has not still holds the state the race
                // started from, whose objective values belong to an earlier epoch.
                nextState = stateMerger.Merge(entries.Where(entry => entry.HasMoved).Select(entry => entry.LastState!).ToArray(), problem.Objective);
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
            using var entry = CreateEntry(incumbent!, incumbentAlgorithm, previousState, random.Fork("Contender").Fork(0));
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
            // A single contender has no rival to lead, so its race lasts the whole epoch.
            if (entries.Count < 2 || earlyTerminationStrength is not > 0)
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

        private Entry CreateEntry(MetaOptimizationGenotype candidate, TAlgorithm? sourceAlgorithm, TSearchState? initialState, IRandomNumberGenerator random)
        {
            var algorithm = algorithmBuilder(candidate, sourceAlgorithm);
            return new Entry(algorithm, evaluatorSelector(algorithm), candidate, problem, random, initialState, scope.CancellationToken, scope, modelObservationInterval, objectiveValueSelector);
        }

        private MetaOptimizationGenotype CreateChallenger(MetaOptimizationGenotype currentIncumbent, IRandomNumberGenerator random) =>
            TryReviveFromHallOfFame(currentIncumbent, random) ?? mutator.Mutate([currentIncumbent], random)[0];

        private MetaOptimizationGenotype? TryReviveFromHallOfFame(MetaOptimizationGenotype currentIncumbent, IRandomNumberGenerator random)
        {
            if (hallOfFame.Count < 2 || hallOfFameStrength is not > 0 || !random.NextBool(hallOfFameStrength))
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
        private readonly PerformanceTrackingEvaluatorObserver performanceObserver;
        // The contender with its evaluator observed by this entry's tracker, ending an iteration of the problem at each of
        // its states, so the race's epoch also ends under UpdatePolicy.AfterEachIteration. A builder that applies the
        // updates itself changes nothing, because a second wrapper finds no update pending. The graph is built once, so a
        // restart resolves the same graph and the tracker spans restarts; it is never persisted or handed out.
        private readonly IAlgorithm<TCandidate, TSearchState> tracked;
        private readonly IRandomNumberGenerator random;
        private int startedRuns;
        private IEnumerator<TSearchState>? running;

        public Entry(TAlgorithm algorithm, IOperator<Evaluation, TCandidate> evaluator, MetaOptimizationGenotype candidate, TProblem problem, IRandomNumberGenerator random,
                     TSearchState? initialState, CancellationToken ct, ResolutionScope parentRegistry, int modelObservationInterval, Func<ObjectiveVector, double> objectiveValueSelector)
        {
            Algorithm = algorithm;
            ParentRegistry = parentRegistry;
            performanceObserver = new PerformanceTrackingEvaluatorObserver(modelObservationInterval, objectiveValueSelector);
            tracked = ((IAlgorithm<TCandidate, TSearchState>)algorithm).ApplyingIterationUpdates()
                .Substitute(evaluator.Invocations.Observing(performanceObserver.AfterEvaluation));
            Candidate = candidate;
            LastState = initialState;
            this.random = random;
            running = CreateEnumerator(problem, initialState, ct);
        }

        public MetaOptimizationGenotype Candidate { get; }

        /// <summary>What the builder returned, without the tracker, so a challenger built from it does not inherit the tracking.</summary>
        public TAlgorithm Algorithm { get; }
        private ResolutionScope ParentRegistry { get; }

        /// <summary>The state a restart continues from: the latest of this entry, or the initial one before its first move.</summary>
        public TSearchState? LastState { get; private set; }

        /// <summary>Whether <see cref="LastState"/> is a state of this entry rather than the initial one.</summary>
        public bool HasMoved { get; private set; }

        public int UsedCount => performanceObserver.EvaluatedCandidateCount;
        public ObjectiveVector? CurrentBestObjectiveVector => performanceObserver.CurrentBestObjectiveVector;
        public double? CurrentBestObjectiveValue => performanceObserver.CurrentBestObjectiveValue;
        public int ModelObservationCount => performanceObserver.ModelObservationCount;

        public double PredictObjectiveValue(double x) => performanceObserver.PredictObjectiveValue(x);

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
            HasMoved = true;
            return LastState;
        }

        public void Dispose()
        {
            var current = running;
            running = null;
            current?.Dispose();
        }

        // Each restart builds fresh executors in a child scope of its own, from the graph this entry built once, and forks
        // its own generator, so it does not replay the draws of the run before it.
        private IEnumerator<TSearchState> CreateEnumerator(TProblem problem, TSearchState? initialState, CancellationToken ct)
        {
            var executor = ParentRegistry.CreateChildScope().Resolve<TCandidate, TSearchSpace, TProblem, TSearchState>(tracked, problem);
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
            this.modelObservationInterval = modelObservationInterval;
            this.objectiveValueSelector = objectiveValueSelector;
            nextModelObservationAt = modelObservationInterval;
        }

        public int EvaluatedCandidateCount { get; private set; }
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
            var batchBest = objectiveVectors.MinBy(x => x, comparer)!;
            if (CurrentBestObjectiveVector is null || comparer.Compare(batchBest, CurrentBestObjectiveVector) < 0)
                CurrentBestObjectiveVector = batchBest;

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
