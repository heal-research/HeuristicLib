namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>A rule that a formula does not follow.</summary>
/// <param name="Rule">The rule.</param>
/// <param name="Points">
/// The places that show why, as far as the rule names some. If a formula has too many occurrences, these are the ones after
/// the last allowed one. If something is missing, there is no place to show.
/// </param>
public sealed record RuleViolation(ExpressionRule Rule, ValueArray<ExpressionPoint> Points);
