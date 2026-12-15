using HEAL.HeuristicLib.Problems.MachineLearning;

namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public partial class AutoEcPaperScenarioTests
{
    [Fact]
    public async Task SymbolicRegressionVariants_WithPersistentRefinement_CompleteBoundedRaces()
    {
        foreach (var kind in Enum.GetValues<AutoEcChildAlgorithmKind>())
        {
            var scenario = new SlidingWindowSymRegAutoEcScenario(kind, targetEpochChanges: 2, noRacers: 1, epochLength: 64);
            var result = await RunScenario(scenario);
            result.Input.BaseAlgorithm.StaticParameters["Refiner"].ShouldBe(nameof(NumericParameterFittingRefiner));
            AssertScenarioProducesExperimentSignals(result, minQualityEpochs: 2, minBbcpChanges: 1);
        }
    }
}
