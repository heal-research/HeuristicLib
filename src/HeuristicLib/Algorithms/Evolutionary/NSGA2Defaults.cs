using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Algorithms;

/// <inheritdoc cref="GeneticAlgorithmDefaults" path="/summary"/>
/// <remarks><inheritdoc cref="GeneticAlgorithmDefaults" path="/remarks/node()"/></remarks>
#pragma warning disable S101
public static class NSGA2Defaults
#pragma warning restore S101
{
    // The default selector and replacer must agree on whether equal objective vectors dominate one another.
    private const bool DominateOnEquals = true;

    public const int PopulationSize = 100;

    /// <inheritdoc cref="GeneticAlgorithmDefaults.MaximumGenerations"/>
    public const int MaximumGenerations = GeneticAlgorithmDefaults.MaximumGenerations;

    public const double MutationRate = GeneticAlgorithmDefaults.MutationRate;

    public static IOperator<Selection, TCandidate> Selector<TCandidate>() =>
        new ParetoCrowdingTournamentSelector<TCandidate>(DominateOnEquals);

    public static IOperator<Replacement, TCandidate> Replacer<TCandidate>() =>
        new ParetoCrowdingReplacer<TCandidate>(DominateOnEquals);

    public static IOperator<Evaluation, TCandidate> Evaluator<TCandidate>() =>
        new ProblemEvaluator<TCandidate>();
}
