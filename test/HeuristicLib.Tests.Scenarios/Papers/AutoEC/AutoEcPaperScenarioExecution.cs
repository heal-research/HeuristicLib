using System.Text.Json;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.SearchSpaces;
using MetaOptimizationGenotype = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector>;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public partial class AutoEcPaperScenarioTests
{
    private static void AssertScenarioProducesExperimentSignals(
        AutoEcScenarioResult result,
        int minQualityEpochs,
        int minBbcpChanges)
    {
        result.Output.FinalPopulationSize.ShouldBeGreaterThan(0);
        result.Output.QualityCurve.Count.ShouldBeGreaterThanOrEqualTo(minQualityEpochs);
        result.Output.QualityCurve.Select(entry => entry.Timing.Epoch).Distinct().Count()
              .ShouldBeGreaterThanOrEqualTo(minQualityEpochs);
        result.Output.BestBeforeChange.Count.ShouldBeGreaterThanOrEqualTo(minBbcpChanges);
        double.IsFinite(result.Output.BestBeforeChangePerformance).ShouldBeTrue();
        if (result.Input.Trace?.Mode == "EpochSummary")
        {
            result.Output.RacingQualityTrace.ShouldBeEmpty();
            result.Output.QualityCurve.Count.ShouldBe(result.Output.QualityCurve.Select(point => point.Timing.Epoch).Distinct().Count());
            result.Output.QualityCurve.ShouldAllBe(point => point.Candidate == string.Empty);
            result.Output.BestBeforeChange.ShouldAllBe(point => point.Candidate == string.Empty);
        }
        else
            result.Output.RacingQualityTrace.Count.ShouldBeGreaterThan(0);
        var expectedContenderSlots = Enumerable.Range(0, result.Input.Racer.NoRacers).ToArray();
        result.Output.RacingQualityTrace.ShouldAllBe(point =>
            point.ContenderIndex >= 0 && point.ContenderIndex < result.Input.Racer.NoRacers);
        var postBurnInTrace = result.Output.RacingQualityTrace
                                    .Where(point => point.Epoch >= result.Input.Racer.BurnInEpochs)
                                    .ToArray();
        if (postBurnInTrace.Length > 0)
        {
            postBurnInTrace.GroupBy(point => point.Race)
                           .Select(group => group.Select(point => point.ContenderIndex)
                                                 .Distinct()
                                                 .Order()
                                                 .ToArray())
                           .ShouldContain(contenderSlots => contenderSlots.SequenceEqual(expectedContenderSlots));
        }

        var json = JsonSerializer.Serialize(result, JsonOptions);
        using var parsed = JsonDocument.Parse(json);
        parsed.RootElement.GetProperty(nameof(AutoEcScenarioResult.SchemaVersion)).GetString()
              .ShouldBe("auto-ec-scenario-result/v1");
    }

    private static async Task<AutoEcScenarioResult> RunScenario<TCandidate, TSearchSpace, TProblem>(
        AutoEcPaperScenario<TCandidate, TSearchSpace, TProblem> scenario,
        MetaOptimizationGenotype? initialConfiguration = null,
        bool lowFootprint = false)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
    {
        if (lowFootprint)
            return await RunCompactScenario(scenario, initialConfiguration);
        using var problem = scenario.CreateProblem();
        var evaluator = scenario.CreateEvaluator(problem);
        var epoch = Clock.FromEpoch(problem);
        var evaluations = new ProblemEvaluationClock(() => problem.TotalEvaluations);
        var qualityCurve = evaluator.Invocations.Trace(observation => observation.Candidates.ToEvaluated(observation.ObjectiveVectors).MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!, [epoch, evaluations]);
        var bbcp = scenario.CreateBestBeforeChangePerformanceAnalysis(evaluator);
        evaluator = evaluator.Substitute(qualityCurve, bbcp);
        var racing = scenario.CreateRacingAlgorithm(problem, evaluator, initialConfiguration);
        var run = racing.CreateRun(problem, RandomNumberGenerator.Create(scenario.RunSeed), cancellationToken: TestContext.Current.CancellationToken);
        var stream = run.Stream();
        var finalState = await RunUntilEpochChanges(
            stream,
            problem,
            scenario.TargetEpochChanges,
            TestContext.Current.CancellationToken);


        //test some result aspects
        finalState.Population.EvaluatedCandidates.Count.ShouldBeGreaterThan(0);
        finalState.Population.EvaluatedCandidates.ShouldAllBe(candidate =>
            problem.SearchSpace.Contains(candidate.Candidate));

        return CreateScenarioResult(scenario, problem, finalState,
            ExportQualityCurve(run.Result(qualityCurve).Snapshot(), epoch, evaluations, problem.Objective), run.Result(bbcp));
    }

    private static IReadOnlyList<AutoEcQualityCurvePoint> ExportQualityCurve<TCandidate>(
        TraceSnapshot<EvaluatedCandidate<TCandidate>> trace,
        IClock<int> epochClock,
        IClock<long> evaluationClock,
        ObjectiveDirections objective)
    {
        var result = new List<AutoEcQualityCurvePoint>(trace.Count);
        EvaluatedCandidate<TCandidate>? best = null;
        int? bestEpoch = null;
        foreach (var point in trace)
        {
            var epoch = point.At(epochClock);
            if (best is null || bestEpoch != epoch ||
                objective.GetRequiredTotalOrder().Compare(point.Value.ObjectiveVector, best!.ObjectiveVector) < 0)
            {
                best = point.Value;
                bestEpoch = epoch;
            }

            // Keep every observed batch boundary, including plateaus. Generation-boundary updates ensure all
            // candidates in each batch were evaluated in this epoch, even after the evaluation budget fell due.
            result.Add(new AutoEcQualityCurvePoint(
                new AutoEcEvaluationTiming(point.At(evaluationClock), epoch, true),
                AutoEcScenarioResultExport.Export(best!.ObjectiveVector), FormatCandidate(best!.Candidate)));
        }
        return result;
    }

    private sealed class ProblemEvaluationClock(Func<long> readEvaluations) : IClock<long>
    {
        public IClockReading<long> CreateExecutionNode(ResolutionScope scope) => new Reading(readEvaluations);
        private sealed class Reading(Func<long> read) : IClockReading<long>
        {
            public long Read() => read();
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private static AutoEcScenarioResult CreateScenarioResult<TCandidate, TSearchSpace, TProblem>(
        AutoEcPaperScenario<TCandidate, TSearchSpace, TProblem> scenario,
        TProblem problem,
        PopulationState<TCandidate> finalState,
        IReadOnlyList<AutoEcQualityCurvePoint> qualityResult,
        BestBeforeChangePerformance<TCandidate> bbcpResult,
        bool lowFootprint = false,
        IReadOnlyDictionary<int, AutoEcEvaluationTiming>? retainedBestTimings = null)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
    {
        var input = new AutoEcScenarioInput(
            scenario.ScenarioName,
            scenario.CreateProblemDescription(),
            new AutoEcSeedPlan(scenario.ProblemSeed, scenario.RunSeed),
            new AutoEcRacerParameters(
                scenario.NoRacers,
                scenario.BurnInEpochs,
                scenario.EarlyTerminationStrength,
                scenario.HallOfFameStrength,
                scenario.MinimumModelObservationCount,
                scenario.ModelObservationInterval,
                scenario.MetaMutationStrength,
                scenario.TargetEpochChanges),
            scenario.CreateBaseAlgorithmDescription(),
            scenario.HyperParameterRanges,
            lowFootprint
                ? new AutoEcTraceDescription("EpochSummary", "Last legal batch boundary per epoch with best-so-far quality", false, false)
                : new AutoEcTraceDescription("Full", "Every batch boundary", true, true));

        var bestTimingByEpoch = retainedBestTimings ?? qualityResult.GroupBy(point => point.Timing.Epoch)
            .ToDictionary(group => group.Key, group => group.MinBy(
                point => new ObjectiveVector(point.ObjectiveVector), problem.Objective.GetRequiredTotalOrder())!.Timing);
        var output = new AutoEcScenarioOutput(
            problem.CurrentEpoch,
            problem.TotalEvaluations,
            finalState.Population.EvaluatedCandidates.Count,
            bbcpResult.Performance,
            qualityResult,
            bbcpResult.BestBeforeChange.Select(point => new AutoEcBestBeforeChangePoint(
                bestTimingByEpoch[point.Epoch],
                AutoEcScenarioResultExport.Export(point.ObjectiveVector),
                point.ObjectiveValue,
                lowFootprint ? string.Empty : FormatCandidate(point.Candidate))).ToArray(),
            scenario.QualityTrace.Points.Select(point => new AutoEcRacingQualityTracePoint(
                point.Race,
                point.Epoch,
                point.ContenderIndex,
                point.IsIncumbent,
                point.Origin.ToString(),
                AutoEcScenarioResultExport.Export(point.Configuration),
                AutoEcScenarioResultExport.Export(point.ObjectiveVector),
                point.ObjectiveValue,
                point.ProblemEvaluationCount,
                point.ContenderEvaluationCount,
                FormatCandidate(point.Candidate))).ToArray(),
            scenario.QualityTrace.Races.Select(race => new AutoEcRacingRaceSummary(
                race.Race,
                race.Epoch,
                race.TerminationReason.ToString(),
                race.WinnerContenderIndex,
                AutoEcScenarioResultExport.Export(race.WinnerConfiguration),
                race.ProblemEvaluationCount)).ToArray());

        return new AutoEcScenarioResult("auto-ec-scenario-result/v1", input, output);
    }

    private static string FormatCandidate<TCandidate>(TCandidate candidate) => candidate?.ToString() ?? string.Empty;

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "HEAL.HeuristicLib.slnx")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not find the repository root.");
    }

    private static async Task<TSearchState> RunUntilEpochChanges<TProblem, TCandidate, TSearchSpace, TSearchState>(
        IAsyncEnumerable<TSearchState> stream,
        DynamicProblem<TProblem, TCandidate, TSearchSpace> problem,
        int epochChanges,
        CancellationToken cancellationToken)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TSearchState : class
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(epochChanges);

        var initialEpoch = problem.CurrentEpoch;
        TSearchState? finalState = null;
        await using var enumerator = stream.GetAsyncEnumerator(cancellationToken);
        while (problem.CurrentEpoch - initialEpoch < epochChanges)
        {
            var hasNext = await enumerator.MoveNextAsync();
            hasNext.ShouldBeTrue();
            finalState = enumerator.Current;
        }

        return finalState ?? throw new InvalidOperationException("The stream did not produce a state.");
    }

    private sealed record PermutationCacheKeySelector : ICacheKeySelector<Permutation, string>
    {
        public static PermutationCacheKeySelector Instance { get; } = new();

        public string SelectKey(Permutation candidate) => string.Join(",", candidate);
    }

    private static string? FindLocalFile(params string[] relativePathParts)
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(new[] { directory.FullName }.Concat(relativePathParts).ToArray());
            if (File.Exists(candidate))
                return candidate;

            directory = directory.Parent;
        }

        return null;
    }
}
