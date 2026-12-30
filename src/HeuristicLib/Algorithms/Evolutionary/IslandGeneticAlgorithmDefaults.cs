namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>The starting points an island genetic algorithm uses for settings and operators the caller does not supply.</summary>
/// <remarks><inheritdoc cref="GeneticAlgorithmDefaults" path="/remarks/node()"/></remarks>
public static class IslandGeneticAlgorithmDefaults
{
    public const int NumberOfIslands = 5;

    public const int IslandSize = GeneticAlgorithmDefaults.PopulationSize;

    public const int MigrationInterval = 20;

    /// <summary>A share of the island size.</summary>
    public static CountOrFraction Migrants { get; } = 0.15;

    public static MigrationTopology Topology { get; } = MigrationTopology.Ring;

    /// <inheritdoc cref="GeneticAlgorithmDefaults.MaximumGenerations"/>
    public const int MaximumGenerations = GeneticAlgorithmDefaults.MaximumGenerations;

    public const double MutationRate = GeneticAlgorithmDefaults.MutationRate;

    public static CountOrFraction Elites { get; } = GeneticAlgorithmDefaults.Elites;

    public static IOperator<Selection, TCandidate> Selector<TCandidate>() => GeneticAlgorithmDefaults.Selector<TCandidate>();

    public static IOperator<Evaluation, TCandidate> Evaluator<TCandidate>() => GeneticAlgorithmDefaults.Evaluator<TCandidate>();

    /// <summary>The best candidates of an island emigrate.</summary>
    public static IOperator<Selection, TCandidate> EmigrantSelector<TCandidate>() => new BestSelector<TCandidate>();

    /// <summary>An immigrant replaces a resident only when it is better.</summary>
    public static IOperator<Replacement, TCandidate> ImmigrantReplacer<TCandidate>() => new PlusSelectionReplacer<TCandidate>();
}
