using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Algorithms;

/// <inheritdoc cref="GeneticAlgorithmDefaults" path="/summary"/>
/// <remarks><inheritdoc cref="GeneticAlgorithmDefaults" path="/remarks/node()"/></remarks>
#pragma warning disable S101
public static class CMAEvolutionStrategyDefaults
#pragma warning restore S101
{
    /// <inheritdoc cref="GeneticAlgorithmDefaults.MaximumGenerations"/>
    public const int MaximumGenerations = GeneticAlgorithmDefaults.MaximumGenerations;

    /// <summary>The initial step size of a variable as a share of the distance between its bounds.</summary>
    /// <remarks>Recommended by Hansen (2016), The CMA Evolution Strategy: A Tutorial, arXiv:1604.00772, Figure 6.</remarks>
    public const double InitialStepSizeRatio = 0.3;

    /// <summary>The number of candidates per generation for a number of variables, 4 + ⌊3 ln n⌋.</summary>
    /// <remarks>Hansen (2016), The CMA Evolution Strategy: A Tutorial, arXiv:1604.00772, Equation 48.</remarks>
    public static int PopulationSize(int numberOfVariables) => 4 + (int)(3 * Math.Log(numberOfVariables));

    public static IOperator<Creation, RealVector> Creator() => new UniformDistributedCreator();

    public static IOperator<Evaluation, RealVector> Evaluator() => new ProblemEvaluator<RealVector>();
}
