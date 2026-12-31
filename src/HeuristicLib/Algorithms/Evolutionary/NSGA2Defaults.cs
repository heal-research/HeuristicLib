namespace HEAL.HeuristicLib.Evolutionary;

/// <inheritdoc cref="GeneticAlgorithmDefaults" path="/summary"/>
/// <remarks><inheritdoc cref="GeneticAlgorithmDefaults" path="/remarks/node()"/></remarks>
#pragma warning disable S101
public static class NSGA2Defaults
#pragma warning restore S101
{
    public const int PopulationSize = 100;

    /// <inheritdoc cref="GeneticAlgorithmDefaults.MaximumGenerations"/>
    public const int MaximumGenerations = GeneticAlgorithmDefaults.MaximumGenerations;

    public const double MutationRate = GeneticAlgorithmDefaults.MutationRate;

    public const bool DominateOnEqualities = true;

    public static IOperator<Selection, TCandidate> Selector<TCandidate>(bool dominateOnEqualities = DominateOnEqualities)
    {
        return new ParetoCrowdingTournamentSelector<TCandidate>(dominateOnEqualities);
    }

    public static IOperator<Evaluation, TCandidate> Evaluator<TCandidate>() =>
        new ProblemEvaluator<TCandidate>();
}
