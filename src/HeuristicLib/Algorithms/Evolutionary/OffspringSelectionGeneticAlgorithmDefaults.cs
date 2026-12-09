using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>
/// The starting points an offspring selection genetic algorithm uses for settings and operators the caller does not
/// supply.
/// </summary>
/// <remarks><inheritdoc cref="GeneticAlgorithmDefaults" path="/remarks/node()"/></remarks>
public static class OffspringSelectionGeneticAlgorithmDefaults
{
    public const int PopulationSize = GeneticAlgorithmDefaults.PopulationSize;

    /// <inheritdoc cref="GeneticAlgorithmDefaults.MaximumGenerations"/>
    public const int MaximumGenerations = GeneticAlgorithmDefaults.MaximumGenerations;

    public const double MutationRate = GeneticAlgorithmDefaults.MutationRate;

    public const int Elites = GeneticAlgorithmDefaults.Elites;

    public const double SuccessRatio = 1;

    public const double MaximumSelectionPressure = 100;

    public const int OffspringBatchSize = 100;

    public const bool CompareBeforeMutation = false;

    /// <summary>An offspring has to be better than its better parent.</summary>
    public static ComparisonFactor ComparisonFactor { get; } = new FixedComparisonFactor(1);

    public static IOperator<Selection, TCandidate> Selector<TCandidate>() => GeneticAlgorithmDefaults.Selector<TCandidate>();

    public static IOperator<Evaluation, TCandidate> Evaluator<TCandidate>() => GeneticAlgorithmDefaults.Evaluator<TCandidate>();
}
