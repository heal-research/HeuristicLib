using System.Collections.Concurrent;
using System.Text.Json;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Inspection;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public partial class AutoEcPaperScenarioTests
{
    [Fact]
    public void PaperExperimentOptions_FamilyFilterPreservesSeedsAndPairing()
    {
        var all = CreateMatrixWorkItems(MatrixScaffoldTspFiles, MatrixScaffoldQapFiles);
        var tsp = SelectMatrixWorkItems(MatrixScaffoldTspFiles, MatrixScaffoldQapFiles, ["activated-tsp"]);
        tsp.Length.ShouldBe(360);
        tsp.ShouldBe(all.Where(item => item.ProblemKey == "activated-tsp"));
        tsp.Select(MatrixSeeds).ShouldBe(all.Where(item => item.ProblemKey == "activated-tsp").Select(MatrixSeeds));
        SelectMatrixWorkItems(MatrixScaffoldTspFiles, MatrixScaffoldQapFiles, []).ShouldBe(all);
        Should.Throw<ArgumentException>(() => SelectMatrixWorkItems([], [], ["typo"]));
    }

    [Fact]
    public void CompactTracing_MatchesFullTracingForTheSameObservations()
    {
        var instance = MatrixScaffoldRegressionConfigs[0].CreateInstance(321);
        var scenario = new ConceptDriftSymRegAutoEcScenario(instance);
        using var problem = scenario.CreateProblem();
        var evaluator = scenario.CreateEvaluator(problem);
        var epoch = Clock.FromEpoch(problem);
        var evaluations = new ProblemEvaluationClock(() => problem.TotalEvaluations);
        var compact = new EpochEndpointAnalyzer<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>(problem, evaluator);
        var full = evaluator.Invocations.Trace(observation => observation.Candidates.ToEvaluated(observation.ObjectiveVectors)
            .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!, [epoch, evaluations]);
        var scope = ResolutionScope.Create();
        var execution = scope.For<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>(problem)
            .Resolve(evaluator.Substitute(compact, full));
        for (var index = 0; index < 3; index++)
        {
            execution.Evaluate([instance.Targets[^1]], RandomNumberGenerator.Create(index));
            execution.Evaluate([problem.CurrentTarget], RandomNumberGenerator.Create(index));
            problem.UpdateOnce();
        }
        var expected = ExportQualityCurve(scope.Results.Result(full).Snapshot(), epoch, evaluations, problem.Objective)
            .GroupBy(point => point.Timing.Epoch).Select(group => group.Last()).ToArray();
        var actual = scope.Results.Result(compact).Endpoints;
        actual.Count.ShouldBe(expected.Length);
        foreach (var (left, right) in actual.Zip(expected))
        {
            left.Timing.ShouldBe(right.Timing);
            left.ObjectiveVector.ShouldBe(right.ObjectiveVector);
        }
    }

    [Theory]
    [InlineData("moving-peaks")]
    [InlineData("concept-drift-symreg")]
    public async Task PaperExperimentOptions_CompactTracingPreservesResults(string family)
    {
        AutoEcScenarioResult full;
        AutoEcScenarioResult compact;
        if (family == "moving-peaks")
        {
            var scenario = new MovingPeaksAutoEcScenario(targetEpochChanges: 4, epochLength: 128);
            full = await RunScenario(scenario);
            compact = await RunScenario(scenario, lowFootprint: true);
        }
        else
        {
            var instance = MatrixScaffoldRegressionConfigs[0].CreateInstance(321);
            var scenario = new ConceptDriftSymRegAutoEcScenario(instance, targetEpochChanges: 4, epochLength: 128);
            full = await RunScenario(scenario);
            compact = await RunScenario(scenario, lowFootprint: true);
        }
        AssertScenarioProducesExperimentSignals(compact, minQualityEpochs: 4, minBbcpChanges: 4);
        compact.Input.Trace!.IncludesCandidateStrings.ShouldBeFalse();
        compact.Input.Trace.IncludesRacingQualityTrace.ShouldBeFalse();
        compact.Output.ProblemEvaluationCount.ShouldBe(full.Output.ProblemEvaluationCount);
        compact.Output.FinalPopulationSize.ShouldBe(full.Output.FinalPopulationSize);
        // Repeated LM fits vary numerically; clocks, counts and race decisions below must still match exactly.
        const double fittingRelativeTolerance = 1e-7;
        compact.Output.BestBeforeChangePerformance.ShouldBe(full.Output.BestBeforeChangePerformance,
            fittingRelativeTolerance * Math.Max(1, Math.Abs(full.Output.BestBeforeChangePerformance)));
        var endpoints = full.Output.QualityCurve.GroupBy(point => point.Timing.Epoch).Select(group => group.Last()).ToArray();
        compact.Output.QualityCurve.Select(point => point.Timing).ShouldBe(endpoints.Select(point => point.Timing));
        foreach (var (actual, expected) in compact.Output.QualityCurve.Zip(endpoints))
            actual.ObjectiveVector[0].ShouldBe(expected.ObjectiveVector[0], fittingRelativeTolerance * Math.Max(1, Math.Abs(expected.ObjectiveVector[0])));
        compact.Output.BestBeforeChange.Select(point => point.Timing).ShouldBe(full.Output.BestBeforeChange.Select(point => point.Timing));
        foreach (var (actual, expected) in compact.Output.BestBeforeChange.Zip(full.Output.BestBeforeChange))
            actual.ObjectiveValue.ShouldBe(expected.ObjectiveValue, fittingRelativeTolerance * Math.Max(1, Math.Abs(expected.ObjectiveValue)));
        JsonSerializer.Serialize(compact.Output.RacingRaces).ShouldBe(JsonSerializer.Serialize(full.Output.RacingRaces));
        JsonSerializer.Serialize(compact).Length.ShouldBeLessThan(JsonSerializer.Serialize(full).Length);
    }

    [Theory]
    [InlineData(500, "moving-peaks")]
    [InlineData(1000, "moving-peaks")]
    [InlineData(2000, "moving-peaks")]
    [InlineData(1000, "interpolated-qap")]
    [InlineData(2000, "concept-drift-symreg")]
    [InlineData(500, "activated-tsp")]
    [InlineData(1000, "activated-tsp")]
    [InlineData(2000, "activated-tsp")]
    public async Task PaperExperimentOptions_DispatchesEpochLengthAndWritesCompactBatch(int epochLength, string family)
    {
        var ct = TestContext.Current.CancellationToken;
        var directory = RegressionSmokeDirectory($"compact-{family}-{epochLength}");
        var runsDirectory = Path.Combine(directory, "runs");
        Directory.CreateDirectory(runsDirectory);
        var candidates = CreateMatrixWorkItems(MatrixScaffoldTspFiles, MatrixScaffoldQapFiles);
        var item = candidates.First(item => item.ProblemKey == family && item.AlgorithmKind == AutoEcChildAlgorithmKind.GeneticAlgorithm);
        string? concorde = null;
        if (family == "activated-tsp")
        {
            var tspFile = FindLocalFile("tsp", "burma14.tsp");
            concorde = FindLocalFile("for_Agent", "Concorde", "executablescygwin", "concorde.exe");
            if (tspFile is null || concorde is null)
                return;
            item = item with { TspFile = tspFile, InstanceKey = "burma14" };
        }
        if (family == "interpolated-qap")
            item = item with { QapFile = null, InstanceKey = "synthetic-4-a" };
        var workItems = new[] { item };
        var instances = await ArchiveRegressionInstances(workItems, directory, ct);
        var context = new ExperimentContext(new ConcurrentBag<AutoEcScenarioBatchRun>(), concorde, runsDirectory,
            directory, Path.GetFileName(directory), instances, TargetEpochChanges: 2, EpochLength: epochLength, LowFootprint: true);
        var (problemSeed, runSeed) = MatrixSeeds(item);
        await RunAndWriteScenario(item, problemSeed, runSeed, context, ct);
        await WriteManifest(workItems, context, ct);
        var manifest = JsonSerializer.Deserialize<AutoEcScenarioBatchManifest>(await File.ReadAllTextAsync(Path.Combine(directory, "manifest.json"), ct))!;
        manifest.Experiment!.EpochLength.ShouldBe(epochLength);
        manifest.Experiment.TargetEpochChanges.ShouldBe(2);
        manifest.Experiment.LowFootprint.ShouldBeTrue();
        manifest.Experiment.ProblemFamilies.ShouldBe([family]);
        var result = JsonSerializer.Deserialize<AutoEcScenarioResult>(await File.ReadAllTextAsync(Path.Combine(directory, manifest.Runs.Single().File), ct))!;
        result.Input.Problem.Parameters["EpochLength"].ShouldBe(epochLength.ToString());
        result.Input.Racer.TargetEpochChanges.ShouldBe(2);
        result.Output.ObservedEpoch.ShouldBe(2);
        result.Output.ProblemEvaluationCount.ShouldBeGreaterThanOrEqualTo(2L * epochLength);
        result.Output.QualityCurve.Count.ShouldBe(2);
        result.Output.RacingRaces.ShouldNotBeEmpty();
        AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 2, minBbcpChanges: 2);
    }
}
