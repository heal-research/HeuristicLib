using HEAL.HeuristicLib.Algorithms.AutoEC;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.SearchSpaces;
using MetaOptimizationGenotype = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector>;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public partial class AutoEcPaperScenarioTests
{
    private static async Task<AutoEcScenarioResult> RunCompactScenario<TCandidate, TSearchSpace, TProblem>(
        AutoEcPaperScenario<TCandidate, TSearchSpace, TProblem> scenario, MetaOptimizationGenotype? initialConfiguration)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
    {
        using var problem = scenario.CreateProblem();
        var evaluator = scenario.CreateEvaluator(problem);
        var endpoints = new EpochEndpointAnalyzer<TCandidate, TSearchSpace, TProblem>(problem, evaluator);
        var bbcp = scenario.CreateBestBeforeChangePerformanceAnalysis(evaluator);
        evaluator = evaluator.Substitute(endpoints, bbcp);
        var racing = scenario.CreateRacingAlgorithm(problem, evaluator, initialConfiguration, lowFootprint: true);
        var run = racing.CreateRun(problem, RandomNumberGenerator.Create(scenario.RunSeed), cancellationToken: TestContext.Current.CancellationToken);
        var finalState = await RunUntilEpochChanges(run.Stream(),
            problem, scenario.TargetEpochChanges, TestContext.Current.CancellationToken);
        finalState.Population.EvaluatedCandidates.Count.ShouldBeGreaterThan(0);
        finalState.Population.EvaluatedCandidates.ShouldAllBe(candidate => problem.SearchSpace.Contains(candidate.Candidate));
        return CreateScenarioResult(scenario, problem, finalState, run.Result(endpoints).Endpoints, run.Result(bbcp),
            lowFootprint: true, retainedBestTimings: run.Result(endpoints).BestTimings);
    }

    // Keep scalar epoch endpoints, not candidate trees/permutations or per-batch history. Each new batch replaces
    // the epoch's endpoint but preserves the best value and the evaluation count at which that best was first seen.
    private sealed class EpochEndpointAnalyzer<TCandidate, TSearchSpace, TProblem>(TProblem problem, IOperator<Evaluation, TCandidate> evaluator)
        : Analyzer<EpochEndpointResult<TCandidate, TSearchSpace, TProblem>>, IObservationReceiver<EvaluationObservation<TCandidate>>
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
    {
        protected override IReadOnlyList<ISubstitution> CreateSubstitutions() => [evaluator.Invocations.RecordingInto(this)];
        public override EpochEndpointResult<TCandidate, TSearchSpace, TProblem> CreateExecutionNode(ResolutionScope scope) => new(problem);
        public Action<EvaluationObservation<TCandidate>> CreateRecorder(RunResults results) => results.Result(this).ReadBatch;
    }

    private sealed class EpochEndpointResult<TCandidate, TSearchSpace, TProblem>(TProblem problem) : IRunResult
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
    {
        private readonly Lock Sync = new();
        private readonly Dictionary<int, EpochQuality> epochs = [];

        public IReadOnlyList<AutoEcQualityCurvePoint> Endpoints
        {
            get
            {
                lock (Sync)
                    return epochs.OrderBy(pair => pair.Key).Select(pair => new AutoEcQualityCurvePoint(
                        pair.Value.EndpointTiming, AutoEcScenarioResultExport.Export(pair.Value.Best), string.Empty)).ToArray();
            }
        }

        public IReadOnlyDictionary<int, AutoEcEvaluationTiming> BestTimings
        {
            get { lock (Sync) return epochs.ToDictionary(pair => pair.Key, pair => pair.Value.BestTiming); }
        }

        public void ReadBatch(EvaluationObservation<TCandidate> observation)
        {
            if (observation.ObjectiveVectors.Count == 0)
                return;
            var comparer = problem.Objective.GetRequiredTotalOrder();
            var batchBest = observation.ObjectiveVectors.MinBy(vector => vector, comparer)!;
            var epoch = problem.CurrentEpoch;
            var timing = new AutoEcEvaluationTiming(problem.TotalEvaluations, epoch, true);
            lock (Sync)
            {
                if (!epochs.TryGetValue(epoch, out var current) || comparer.Compare(batchBest, current.Best) < 0)
                    epochs[epoch] = new EpochQuality(batchBest, timing, timing);
                else
                    epochs[epoch] = current with { EndpointTiming = timing };
            }
        }

        private sealed record EpochQuality(ObjectiveVector Best, AutoEcEvaluationTiming EndpointTiming, AutoEcEvaluationTiming BestTiming);
    }

    private sealed class RaceSummaryTraceSink<TCandidate>(DynamicRacingQualityTrace<TCandidate> trace)
        : IDynamicRacingQualityTraceSink<TCandidate>
    {
        public void Add(DynamicRacingQualityTracePoint<TCandidate> point)
        {
            // Contender performance still consumes every observation; compact storage retains only race decisions.
        }

        public void AddRace(DynamicRacingRaceSummary race) => trace.AddRace(race);
    }
}
