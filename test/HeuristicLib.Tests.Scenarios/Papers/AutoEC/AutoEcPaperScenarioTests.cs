using HEAL.HeuristicLib.Problems.Dynamic;
using MetaOptimizationGenotype = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector>;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public partial class AutoEcPaperScenarioTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task MatrixScaffold_ExportsBatchHistoryAndMatchingCompletedEpochPerformance(int noRacers)
    {
        var scenario = new MovingPeaksAutoEcScenario(targetEpochChanges: 3, noRacers: noRacers, epochLength: 50);
        var result = await RunScenario(scenario);
        var curve = result.Output.QualityCurve;
        var epochs = curve.GroupBy(point => point.Timing.Epoch).ToArray();

        result.Input.Problem.Parameters["UpdatePolicy"].ShouldBe(nameof(UpdatePolicy.AfterEachIteration));
        result.Output.ObservedEpoch.ShouldBe(3);
        epochs.Select(group => group.Key).ShouldBe([0, 1, 2]);
        curve.Count.ShouldBeGreaterThan(epochs.Length);
        curve.ShouldAllBe(point => point.Timing.Valid);
        curve.Zip(curve.Skip(1)).ShouldAllBe(pair => pair.First.Timing.EpochCount <= pair.Second.Timing.EpochCount);
        foreach (var epoch in epochs)
        {
            // MPB maximizes: the exported best must not deteriorate within an epoch.
            epoch.Zip(epoch.Skip(1)).ShouldAllBe(pair => pair.First.ObjectiveVector[0] <= pair.Second.ObjectiveVector[0]);
            var bbcp = result.Output.BestBeforeChange.Single(point => point.Timing.Epoch == epoch.Key);
            bbcp.ObjectiveVector.ShouldBe(epoch.Last().ObjectiveVector);
            epoch.ShouldContain(point => point.Timing == bbcp.Timing && point.Candidate == bbcp.Candidate);
        }
        result.Output.BestBeforeChangePerformance.ShouldBe(epochs.Average(group => group.Last().ObjectiveVector[0]), tolerance: 1e-12);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task RunUntilEpochChanges_CountsAppliedUpdatesFromItsStartingEpoch(int updatesPerMove)
    {
        using var problem = new MovingPeaksAutoEcScenario().CreateProblem();
        for (var epoch = 0; epoch < 3; epoch++)
            problem.UpdateOnce();
        var moves = 0;
        var disposed = false;

        var finalState = await RunUntilEpochChanges(AdvanceEpochs(), problem, 2, TestContext.Current.CancellationToken);

        var expectedMoves = updatesPerMove == 1 ? 2 : 1;
        moves.ShouldBe(expectedMoves);
        finalState.ShouldBe($"move {expectedMoves}");
        problem.CurrentEpoch.ShouldBe(3 + expectedMoves * updatesPerMove);
        disposed.ShouldBeTrue();

        async IAsyncEnumerable<string> AdvanceEpochs()
        {
            try
            {
                for (var move = 0; move < 3; move++)
                {
                    moves++;
                    for (var update = 0; update < updatesPerMove; update++)
                        problem.UpdateOnce();
                    yield return $"move {moves}";
                    await Task.CompletedTask;
                }
            }
            finally
            {
                disposed = true;
            }
        }
    }


    [Fact]
    public async Task DynamicRacingGa_OnActivatedTsp_UsesPaperLikeScenario()
    {
        var tspFile = FindLocalFile("tsp", "eil51.tsp");
        var concordePath = FindLocalFile("for_Agent", "Concorde", "executablescygwin", "concorde.exe");
        if (tspFile is null || concordePath is null)
            return;

        var scenario = new ActivatedTspAutoEcScenario(tspFile, concordePath);
        var result = await RunScenario(scenario);

        AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 2, minBbcpChanges: 1);
    }

    [Fact]
    public async Task ActivatedTspAnalysis_UsesReferenceFromEvaluatedEpoch()
    {
        var tspFile = FindLocalFile("tsp", "burma14.tsp");
        var concordePath = FindLocalFile("for_Agent", "Concorde", "executablescygwin", "concorde.exe");
        if (tspFile is null || concordePath is null)
            return;

        var scenario = new ActivatedTspAutoEcScenario(
            tspFile,
            concordePath,
            problemSeed: 31740,
            runSeed: 1623,
            targetEpochChanges: 3,
            noRacers: 1,
            epochLength: 50);
        var result = await RunScenario(scenario);

        AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 2, minBbcpChanges: 1);
        var solverRoot = Path.Combine(FindRepositoryRoot(), "artifacts", "concorde");
        result.Input.Problem.Parameters["ExactSolverWorkingDirectoryRoot"].ShouldBe(solverRoot);
        Directory.Exists(solverRoot).ShouldBeTrue();
        result.Output.QualityCurve
              .Where(point => point.Timing.Valid)
              .ShouldAllBe(point => point.ObjectiveVector[0] >= -1e-12);
        var bbcpFromQualityCurve = result.Output.QualityCurve
                                         .Where(point => point.Timing.Valid && point.Timing.Epoch < result.Output.ObservedEpoch)
                                         .GroupBy(point => point.Timing.Epoch)
                                         .Select(epoch => epoch.Last().ObjectiveVector[0])
                                         .Average();
        result.Output.BestBeforeChangePerformance.ShouldBe(bbcpFromQualityCurve, tolerance: 1e-12);
    }

    [Fact]
    public async Task DynamicRacingGa_OnMovingPeaks_ProducesPaperExperimentSignals()
    {
        var scenario = new MovingPeaksAutoEcScenario();
        var result = await RunScenario(scenario);

        AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 3, minBbcpChanges: 2);
    }

    [Fact]
    public async Task DynamicRacingHypermutation_PreservesResponseAcrossEpochs()
    {
        var ga = new MovingPeaksAutoEcScenario(
            AutoEcChildAlgorithmKind.GeneticAlgorithm,
            problemSeed: 321,
            runSeed: 123,
            targetEpochChanges: 4,
            noRacers: 1,
            epochLength: 100);
        var hypermutation = new MovingPeaksAutoEcScenario(
            AutoEcChildAlgorithmKind.HypermutationGeneticAlgorithm,
            problemSeed: 321,
            runSeed: 123,
            targetEpochChanges: 4,
            noRacers: 1,
            epochLength: 100);

        // Pin Gaussian mutation: the complete catalog also contains a repair-only mutator, for which changing
        // the application rate need not change any candidate and would not exercise the dynamic response.
        var initialConfiguration = new MetaOptimizationGenotype([0.1], [12, 0, 0]);
        var gaResult = await RunScenario(ga, initialConfiguration);
        var hypermutationResult = await RunScenario(hypermutation, initialConfiguration);

        var gaCurve = gaResult.Output.QualityCurve.SelectMany(point => point.ObjectiveVector).ToArray();
        var hypermutationCurve = hypermutationResult.Output.QualityCurve
                                                     .SelectMany(point => point.ObjectiveVector)
                                                     .ToArray();
        gaCurve.SequenceEqual(hypermutationCurve).ShouldBeFalse();
    }

    [Fact]
    public async Task DynamicRacingGa_OnInterpolatedQap_ProducesPaperExperimentSignals()
    {
        var scenario = new InterpolatedQapAutoEcScenario();
        var result = await RunScenario(scenario);

        AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 3, minBbcpChanges: 2);
    }

    [Fact]
    public async Task DynamicRacingGa_OnSlidingWindowSymReg_ProducesPaperExperimentSignals()
    {
        var scenario = new SlidingWindowSymRegAutoEcScenario();
        var result = await RunScenario(scenario);

        AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 3, minBbcpChanges: 2);
    }

    [Fact]
    public async Task DynamicRacingHypermutation_OnSlidingWindowSymReg_RebuildsChooseOneMutator()
    {
        var scenario = new SlidingWindowSymRegAutoEcScenario(
            AutoEcChildAlgorithmKind.HypermutationGeneticAlgorithm,
            targetEpochChanges: 4,
            noRacers: 2,
            epochLength: 100);

        var result = await RunScenario(scenario);

        AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 3, minBbcpChanges: 2);
    }
}
