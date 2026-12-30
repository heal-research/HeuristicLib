namespace HEAL.HeuristicLib.Tests.Architecture;

/// <summary>What the architecture tests expect of the files in a source folder and in the unlisted folders below it.</summary>
/// <param name="Path">The folder below the main or the Experimental project.</param>
/// <param name="Namespace">
/// The namespace its files declare without <c>HEAL.HeuristicLib.</c>, or an empty string for the main namespace.
/// </param>
/// <param name="Kind">The layer responsibility of its files.</param>
/// <param name="Shared">Whether every program shares its files, so that they depend on no choice.</param>
internal sealed record SourceFolder(string Path, string Namespace, string Kind, bool Shared = false);

internal static class SourceFolders
{
    // Adding a folder with a namespace or a layer of its own is a deliberate act, so each one is listed. Unlisted folders
    // below these only sort files.
    internal static readonly SourceFolder[] All =
    [
        new("Algorithms", "", "Content", Shared: true),
        new("Algorithms/BaseClasses", "Algorithms", "Content", Shared: true),
        new("Algorithms/Composition", "Composition", "Content"),
        new("Algorithms/Evolutionary", "Evolutionary", "Content"),
        new("Algorithms/Evolutionary/Analysis", "Evolutionary", "Analysis"),
        new("Algorithms/LocalSearch", "LocalSearch", "Content"),
        new("Algorithms/ParticleSwarm", "ParticleSwarm", "Content"),

        new("Analysis", "", "Analysis", Shared: true),
        new("Analysis/BaseClasses", "Analysis", "Analysis", Shared: true),
        new("Analysis/BaseClasses/Observation", "Analysis", "Observation", Shared: true),

        new("Configuration", "", "Execution", Shared: true),
        new("Configuration/Declarations", "Configuration", "Declarations"),
        new("Configuration/Documents", "Configuration", "Configuration"),

        new("DataTypes", "", "Vocabulary", Shared: true),

        new("Execution", "Execution", "Execution", Shared: true),

        new("Interop/RoarNet", "Interop.RoarNet", "Content"),
        new("Interop/TreeSearchLib", "Interop.TreeSearchLib", "Content"),

        new("Numerics", "Numerics", "Vocabulary"),
        new("Numerics/AutomaticDifferentiation", "Numerics.AutomaticDifferentiation", "Vocabulary"),
        new("Numerics/LeastSquares", "Numerics.LeastSquares", "Vocabulary"),

        new("Objectives", "", "Vocabulary", Shared: true),

        new("Observation", "", "Observation", Shared: true),

        new("Operators", "", "Content", Shared: true),
        new("Operators/BaseClasses", "Operators", "Content", Shared: true),
        new("Operators/Composition", "Composition", "Content"),

        new("Problems", "", "Content", Shared: true),
        new("Problems/BaseClasses", "Problems", "Content", Shared: true),
        new("Problems/DynamicProblems", "DynamicProblems", "Content"),
        new("Problems/DynamicProblems/Analysis", "DynamicProblems", "Analysis"),
        new("Problems/Knapsack", "Knapsack", "Content"),
        new("Problems/MachineLearning", "MachineLearning", "Content"),
        new("Problems/MachineLearning/Legacy", "MachineLearning.Legacy", "Content"),
        new("Problems/MetaOptimization", "MetaOptimization", "Content"),
        new("Problems/PartialProblems", "PartialProblems", "Content"),
        new("Problems/QuadraticAssignment", "QuadraticAssignment", "Content"),
        new("Problems/SymbolicRegression", "SymbolicRegression", "Content"),
        new("Problems/SymbolicRegression/Legacy", "SymbolicRegression.Legacy", "Content"),
        new("Problems/TestFunctions", "TestFunctions", "Content"),
        new("Problems/TestFunctions/BBoB", "TestFunctions.BBoB", "Content"),
        new("Problems/TravelingSalesman", "TravelingSalesman", "Content"),

        new("Random", "", "Vocabulary", Shared: true),
        new("Random/Engines", "Random", "Vocabulary", Shared: true),

        new("Representations", "", "Vocabulary", Shared: true),
        new("Representations/BaseClasses", "Representations", "Content", Shared: true),
        new("Representations/BoolVectors", "BoolVectors", "Content"),
        new("Representations/CompositeCandidates", "CompositeCandidates", "Content"),
        new("Representations/Decoding", "Decoding", "Content"),
        new("Representations/EmptyGenotypes", "EmptyGenotypes", "Content"),
        new("Representations/IntegerVectors", "IntegerVectors", "Content"),
        new("Representations/Permutations", "Permutations", "Content"),
        new("Representations/RealVectors", "RealVectors", "Content"),

        new("Runs", "", "RunHosting", Shared: true),
        new("Runs/Experiments", "Experiments", "RunHosting"),
    ];

    /// <summary>Finds the deepest listed folder that contains a file, given by its path below the project.</summary>
    internal static SourceFolder? Of(string projectPath)
    {
        return All.Where(folder => projectPath.StartsWith(folder.Path + "/", StringComparison.Ordinal))
            .MaxBy(folder => folder.Path.Length);
    }
}
