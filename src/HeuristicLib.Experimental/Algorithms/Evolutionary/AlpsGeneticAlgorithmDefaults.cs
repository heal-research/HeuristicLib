using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Algorithms;

/// <summary>The starting points an ALPS genetic algorithm uses for settings and operators the caller does not supply.</summary>
/// <remarks><inheritdoc cref="GeneticAlgorithmDefaults" path="/remarks/node()"/></remarks>
public static class AlpsGeneticAlgorithmDefaults
{
    private const double SelectionPressure = 4;

    public const int LayerSize = GeneticAlgorithmDefaults.PopulationSize;

    public const int NumberOfLayers = 10;

    public const int AgeGap = 20;

    public static AgingScheme AgingScheme { get; } = AgingScheme.Polynomial;

    public const int MatingPoolRange = 1;

    public const double AgeInheritance = 1;

    /// <inheritdoc cref="GeneticAlgorithmDefaults.MaximumGenerations"/>
    public const int MaximumGenerations = GeneticAlgorithmDefaults.MaximumGenerations;

    public const double MutationRate = GeneticAlgorithmDefaults.MutationRate;

    public const int Elites = GeneticAlgorithmDefaults.Elites;

    /// <summary>A stronger selector than the genetic algorithm's, because reseeding keeps supplying new candidates.</summary>
    public static IOperator<Selection, AgedCandidate<TCandidate>> Selector<TCandidate>()
    {
        return new GeneralizedRankSelector<AgedCandidate<TCandidate>>(SelectionPressure);
    }

    public static IOperator<Evaluation, TCandidate> Evaluator<TCandidate>() => GeneticAlgorithmDefaults.Evaluator<TCandidate>();
}
