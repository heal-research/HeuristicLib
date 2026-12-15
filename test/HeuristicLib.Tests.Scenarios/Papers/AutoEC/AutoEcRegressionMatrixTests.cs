using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Text.Json;
using HEAL.HeuristicLib.Data;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Problems.MachineLearning;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public partial class AutoEcPaperScenarioTests
{
    [Fact]
    public async Task RegressionMatrix_RefitsAndRescoresTransferredPopulationBeforeChildStarts()
    {
        var instance = new DynamicRegressionInstance("linear-refresh",
            new DataFrame([new Series<double>("x", [0.0, 1.0, 2.0, 3.0])]),
            [(Constant(2) * Variable("x") + Constant(1)).Build(), (Constant(-3) * Variable("x") + Constant(4)).Build()],
            [0, 1], [0.0, 0.0, 0.0, 0.0], new RegressionInstanceProvenance("test", "1", null, []));
        using var problem = new ConceptDriftSymbolicRegressionProblem(instance, Metrics.MSE,
            new ExpressionTreeSearchSpace(31, 8, Symbols.MinimalOperations, ["x"]));
        var candidate = instance.Targets[0];
        var state = Population.From([EvaluatedCandidate.From(candidate, new ObjectiveVector(-123.0))]).ToPopulationState();
        problem.UpdateOnce();
        var inspections = 0;
        var child = new InspectTransferredRegressionPopulation((received, currentProblem) =>
        {
            inspections++;
            var survivor = received.Population.Single();
            var loss = Metrics.MSE.Evaluate(survivor.Candidate.Evaluate(currentProblem.CurrentData.Inputs), currentProblem.CurrentData.Target.Values.Span);
            loss.ShouldBeLessThan(1e-8);
            survivor.ObjectiveVector[0].ShouldBe(loss, 1e-12);
            survivor.Candidate.Evaluate(currentProblem.CurrentData.Inputs)[0].ShouldBe(4, 1e-5);
        });
        var wrapper = new RegressionRaceStartAlgorithm(child, ProblemEvaluator.For(problem),
            new NumericParameterFittingRefiner { MaximumIterations = 30 });
        var execution = ResolutionScope.Create().Resolve<ExpressionTree, ExpressionTreeSearchSpace,
            ConceptDriftSymbolicRegressionProblem, PopulationState<ExpressionTree>>(wrapper);
        await foreach (var _ in execution.RunStreamingAsync(problem, RandomNumberGenerator.Create(123), state, TestContext.Current.CancellationToken))
        { }
        inspections.ShouldBe(1);
        state.Population.Single().ObjectiveVector[0].ShouldBe(-123);
    }

    [Fact]
    public void RegressionMatrix_UsesBenchmarkCatalogAndPairedSeeds()
    {
        var workItems = CreateMatrixWorkItems(MatrixScaffoldTspFiles, MatrixScaffoldQapFiles);
        workItems.Length.ShouldBe(1680);
        var regression = workItems.Where(item => item.Regression is not null).ToArray();
        regression.Length.ShouldBe(300);
        regression.Select(item => item.InstanceKey).Distinct().Order().ShouldBe(MatrixScaffoldRegressionConfigs.Select(config => config.Key).Order());
        workItems.ShouldNotContain(item => item.ProblemKey == "sliding-window-symreg");
        regression.ShouldAllBe(item => item.ProblemIndex == 0);
        foreach (var repetition in regression.GroupBy(item => item.Repetition))
            repetition.Select(MatrixSeeds).Distinct().Single().ShouldBe((MatrixProblemSeedRoot + repetition.Key, MatrixRunSeedRoot + repetition.Key));
        // Adding regression variants must not shift the existing MPB, QAP and TSP seed slots.
        workItems.Where(item => item.Regression is null).Select(item => item.ProblemIndex).Distinct().ShouldBe(Enumerable.Range(1, 23));
    }

    [Fact]
    public async Task RegressionMatrix_ArchivesOneReplayableInstancePerCaseAndRepetition()
    {
        var items = CreateMatrixWorkItems([], []).Where(item => item.Regression is not null && item.Repetition < 2).ToArray();
        var directory = RegressionSmokeDirectory("archives");
        var instances = await ArchiveRegressionInstances(items, directory, TestContext.Current.CancellationToken);
        instances.Count.ShouldBe(10);
        Directory.GetFiles(Path.Combine(directory, "instances"), "*.json").Length.ShouldBe(10);
        foreach (var (key, instance) in instances)
        {
            var archived = DynamicRegressionInstanceJson.Deserialize(await File.ReadAllTextAsync(
                Path.Combine(directory, RegressionInstanceFile(key.Key, key.Seed)), TestContext.Current.CancellationToken));
            DynamicRegressionInstanceJson.Serialize(archived).ShouldBe(DynamicRegressionInstanceJson.Serialize(instance));
            var control = instances[(MatrixScaffoldRegressionConfigs[0].Key, key.Seed)];
            instance.Noise.ShouldBe(control.Noise);
            foreach (var column in control.Inputs.Columns.Where(column => instance.Inputs.Columns.Any(other => other.Name == column.Name)))
                instance.Inputs.Get<double>(column.Name).Values.ToArray().ShouldBe(control.Inputs.Get<double>(column.Name).Values.ToArray());
        }
    }

    [Theory]
    [InlineData("friedman-abrupt-control")]
    [InlineData("friedman-incremental")]
    [InlineData("friedman-distractors")]
    [InlineData("oscillatory-product-abrupt")]
    [InlineData("saturating-interaction-abrupt")]
    public async Task RegressionMatrix_AllAlgorithmAndRacerVariants_ExportBoundedResults(string key)
    {
        var items = CreateMatrixWorkItems([], []).Where(item => item.InstanceKey == key && item.Repetition == 0).ToArray();
        items.Length.ShouldBe(6);
        var directory = RegressionSmokeDirectory(key);
        var instances = await ArchiveRegressionInstances(items, directory, TestContext.Current.CancellationToken);
        var runsDirectory = Path.Combine(directory, "runs");
        Directory.CreateDirectory(runsDirectory);
        var context = new ExperimentContext(new ConcurrentBag<AutoEcScenarioBatchRun>(), null,
            runsDirectory, directory, Path.GetFileName(directory), instances, TargetEpochChanges: 3, EpochLength: 128);
        foreach (var item in items)
        {
            var (problemSeed, runSeed) = MatrixSeeds(item);
            await RunAndWriteScenario(item, problemSeed, runSeed, context, TestContext.Current.CancellationToken);
        }
        await WriteManifest(items, context, TestContext.Current.CancellationToken);
        instances.Count.ShouldBe(1);
        foreach (var run in context.ManifestRuns)
        {
            var result = JsonSerializer.Deserialize<AutoEcScenarioResult>(await File.ReadAllTextAsync(
                Path.Combine(directory, run.File), TestContext.Current.CancellationToken), JsonOptions)!;
            result.Input.Problem.Kind.ShouldBe("ConceptDriftSymbolicRegression");
            result.Input.Problem.Parameters["QualityScale"].ShouldBe("RelativeExcessMSE");
            File.Exists(Path.Combine(directory, result.Input.Problem.Parameters["InstanceFile"])).ShouldBeTrue();
            result.Input.BaseAlgorithm.StaticParameters["Refiner"].ShouldBe("NumericParameterFittingRefiner");
            AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 3, minBbcpChanges: 3);
            result.Output.QualityCurve.Select(point => point.Timing.Epoch).Distinct().ShouldBe([0, 1, 2]);
            result.Output.QualityCurve.ShouldAllBe(point => point.Timing.Valid && double.IsFinite(point.ObjectiveVector[0]));
        }
    }

    private static string RegressionSmokeDirectory(string name) => Path.Combine(FindRepositoryRoot(), "artifacts",
        "autoec-paper-smoke", $"{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}-{name}-{Guid.NewGuid():N}");

    private sealed record InspectTransferredRegressionPopulation(
        Action<PopulationState<ExpressionTree>, ConceptDriftSymbolicRegressionProblem> Inspect)
        : Algorithm<InspectTransferredRegressionPopulation, ExpressionTree, ExpressionTreeSearchSpace,
            ConceptDriftSymbolicRegressionProblem, PopulationState<ExpressionTree>>
    {
        public override ExecutionFactory<AlgorithmExecution<ExpressionTree, ExpressionTreeSearchSpace,
            ConceptDriftSymbolicRegressionProblem, PopulationState<ExpressionTree>>> CreateExecutionFactory() => _ => new Execution(Inspect);

        private sealed class Execution(Action<PopulationState<ExpressionTree>, ConceptDriftSymbolicRegressionProblem> inspect)
            : AlgorithmExecution<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem, PopulationState<ExpressionTree>>
        {
            public override async IAsyncEnumerable<PopulationState<ExpressionTree>> RunStreamingAsync(
                ConceptDriftSymbolicRegressionProblem problem, IRandomNumberGenerator random,
                PopulationState<ExpressionTree>? initialState = null, [EnumeratorCancellation] CancellationToken ct = default)
            {
                ct.ThrowIfCancellationRequested();
                inspect(initialState!, problem);
                yield return initialState!;
                await Task.CompletedTask;
            }
        }
    }
}
