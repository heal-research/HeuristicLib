using System.Diagnostics.CodeAnalysis;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Creates a formula or a part of one that fits to its place.</summary>
/// <remarks>
/// Implement it with <see cref="ExpressionPlacement.CreateBuilder"/>, which offers only symbols that fit. Callers use
/// <see cref="ExpressionPlacement.TryCreate"/>, which also checks the result. One creator may serve several threads, so it
/// must not change. An operator that declares its creator as a parameter also gets the settings of the creator checked before
/// a run, with <see cref="IConfigurationNode.Validate"/>.
/// </remarks>
public interface ISubtreeCreator : IConfigurationNode
{
    /// <param name="random">Draws all random choices. Do not fork it, because the operator and its other parts use it too.</param>
    /// <param name="placement">The place and its limits.</param>
    /// <param name="subtree">The new formula or part.</param>
    /// <returns>Whether the creator found one.</returns>
    bool TryCreateSubtree(IRandomNumberGenerator random, ExpressionPlacement placement, [NotNullWhen(true)] out ExpressionTree? subtree);
}
