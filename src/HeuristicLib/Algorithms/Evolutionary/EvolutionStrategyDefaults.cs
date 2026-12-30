namespace HEAL.HeuristicLib.Evolutionary;

/// <inheritdoc cref="GeneticAlgorithmDefaults" path="/summary"/>
/// <remarks><inheritdoc cref="GeneticAlgorithmDefaults" path="/remarks/node()"/></remarks>
public static class EvolutionStrategyDefaults
{
    /// <summary>
    /// The number of parents μ, chosen with <see cref="NumberOfOffspring"/> so that comma selection has a birth surplus.
    /// </summary>
    /// <remarks>
    /// Beyer and Schwefel (2002), Evolution Strategies – A Comprehensive Introduction, Natural Computing 1(1), Section
    /// 2.3, state that self-adaptation at a success probability P requires a selection pressure λ/μ of at least 1/P.
    /// Taking the success probability of one fifth that the 1/5th rule aims for, that is λ ≥ 5μ. With 15 parents and
    /// 100 offspring, λ/μ is about 6.7, and a generation still evaluates 100 offspring.
    /// </remarks>
    public const int PopulationSize = 15;

    /// <inheritdoc cref="GeneticAlgorithmDefaults.MaximumGenerations"/>
    public const int MaximumGenerations = GeneticAlgorithmDefaults.MaximumGenerations;

    /// <summary>
    /// The number of offspring λ, about 6.7 times <see cref="PopulationSize"/>.
    /// </summary>
    /// <remarks><inheritdoc cref="PopulationSize" path="/remarks/node()"/></remarks>
    public static CountOrFraction NumberOfOffspring { get; } = 100;

    public const EvolutionStrategyType Strategy = EvolutionStrategyType.Plus;

    public static IOperator<Selection, TCandidate> Selector<TCandidate>() =>
        new RandomSelector<TCandidate>();

    public static IOperator<Evaluation, TCandidate> Evaluator<TCandidate>() =>
        new ProblemEvaluator<TCandidate>();
}
