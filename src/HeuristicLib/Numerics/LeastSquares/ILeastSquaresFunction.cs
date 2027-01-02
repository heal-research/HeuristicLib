using HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

namespace HEAL.HeuristicLib.Numerics.LeastSquares;

/// <summary>A function that adds up its derivatives itself, because most of them are zero.</summary>
internal interface ILeastSquaresFunction : IDifferentiableFunction
{
    /// <param name="parameters">The parameters.</param>
    /// <param name="targets">The wanted output for each row.</param>
    /// <param name="outputs">Receives one number for each row.</param>
    /// <param name="gradient">Receives Jᵀ(f - y) for the derivatives J, the outputs f and the targets y.</param>
    /// <param name="matrix">Receives JᵀJ, a symmetric matrix.</param>
    void EvaluateSums(
        ReadOnlySpan<double> parameters, ReadOnlySpan<double> targets, Span<double> outputs, Span<double> gradient, Span<double> matrix);
}
