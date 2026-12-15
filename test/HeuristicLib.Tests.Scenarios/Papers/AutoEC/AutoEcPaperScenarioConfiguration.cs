namespace HEAL.HeuristicLib.Tests.Scenarios.Papers.AutoEC;

public partial class AutoEcPaperScenarioTests
{
    private const int MatrixScaffoldTargetEpochChanges = 500;
    private const int MatrixScaffoldEpochLength = 500;

    private enum AutoEcChildAlgorithmKind
    {
        GeneticAlgorithm,
        HypermutationGeneticAlgorithm,
        ChangeTriggeredRandomImmigrantGeneticAlgorithm
    }

    private static string FormatAlgorithmKind(AutoEcChildAlgorithmKind algorithmKind) =>
        algorithmKind switch
        {
            AutoEcChildAlgorithmKind.HypermutationGeneticAlgorithm => "hypermutation-ga",
            AutoEcChildAlgorithmKind.ChangeTriggeredRandomImmigrantGeneticAlgorithm => "change-triggered-riga",
            _ => "ga"
        };
}
