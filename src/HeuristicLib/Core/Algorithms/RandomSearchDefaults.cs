namespace HEAL.HeuristicLib;

/// <summary>
/// The starting points a random search uses for settings and operators the caller does not supply.
/// </summary>
/// <remarks>
/// These are the single source for every construction path, so an omitted value means the same thing wherever it is
/// omitted. The candidate limit equals the default population size times the default generation limit of the genetic
/// algorithm, so that a baseline with default settings has a comparable budget.
/// </remarks>
public static class RandomSearchDefaults
{
    /// <summary>
    /// The candidate limit a random search takes when the caller sets none. A run that should end on a terminator or
    /// budget alone states that by setting the limit to <see langword="null"/>.
    /// </summary>
    public const int MaximumCandidates = 100_000;

    public const int BatchSize = 100;

    public static IOperator<Evaluation, TCandidate> Evaluator<TCandidate>() =>
        new ProblemEvaluator<TCandidate>();
}
