namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>
/// The starting points a G-SEMO uses for settings and operators the caller does not supply.
/// </summary>
/// <remarks><inheritdoc cref="GeneticAlgorithmDefaults" path="/remarks/node()"/></remarks>
#pragma warning disable S101
public static class GSEMODefaults
#pragma warning restore S101
{
    /// <summary>
    /// The iteration limit a G-SEMO takes when the caller sets none. A run that should end on a terminator alone states
    /// that by setting the limit to <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// With the default <see cref="BatchSize"/>, each iteration creates one candidate, so this is as many candidates as
    /// <see cref="NSGA2{TCandidate}"/> creates with its defaults.
    /// </remarks>
    public const int MaximumIterations = NSGA2Defaults.PopulationSize * NSGA2Defaults.MaximumGenerations;

    public const int BatchSize = 1;

    public static IOperator<Evaluation, TCandidate> Evaluator<TCandidate>() => new ProblemEvaluator<TCandidate>();
}
