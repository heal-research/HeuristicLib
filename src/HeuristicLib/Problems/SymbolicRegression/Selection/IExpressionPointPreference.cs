namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Ranks the places among which an operator chooses. <see cref="PointSelection.Prefer"/> uses it.</summary>
/// <remarks>
/// Several threads can use one preference at the same time, so it must not keep anything between calls. It can only order
/// the places, never add or forbid one.
/// </remarks>
public interface IExpressionPointPreference : IConfigurationNode
{
    /// <summary>Gives every candidate a priority. Those with the highest one stay, and equal numbers keep all.</summary>
    /// <param name="random">Draws random decisions. Do not fork it, because the operator and its other parts use it too.</param>
    /// <param name="candidates">The places that are still possible, each before its children. There is at least one.</param>
    /// <param name="destination">
    /// The place in the other formula that a donor replaces, or <see langword="null"/> if the candidates are not donors.
    /// </param>
    /// <param name="priorities">One number for each candidate. All are 0 at the start.</param>
    void Rank(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination, Span<int> priorities);
}
