namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Chooses the place that an operator changes or the part that it takes.</summary>
/// <remarks>
/// <see cref="PointSelection"/> has the usual ones. Several threads can use one selector at the same time, so it must not
/// keep anything between calls.
/// </remarks>
public interface IExpressionPointSelector : IConfigurationNode
{
    /// <summary>Returns the position of one candidate in the list.</summary>
    /// <param name="random">Draws random decisions. Do not fork it, because the operator and its other parts use it too.</param>
    /// <param name="candidates">The possible places, each before its children. There is at least one.</param>
    /// <param name="destination">
    /// The place in the other formula that a donor replaces, or <see langword="null"/> if the candidates are not donors.
    /// </param>
    int Select(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination);
}
