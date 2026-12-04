using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Problems.MachineLearning;

/// <summary>
/// Fits the numeric parameters of an expression to the problem's training data by nonlinear least squares, and returns
/// the expression rebuilt with the fitted values.
/// </summary>
/// <remarks>
/// <para>
/// The parameters are the occurrences of <see cref="EvolvableConstantSymbol"/> in the expression: constants within one
/// evaluation, free variables of the fitted model. PySR and HeuristicLab call this constant optimization.
/// </para>
/// <para>
/// The fit minimizes the mean squared error against the raw training targets, which need not be the problem's
/// configured objective. The fitted expression is therefore returned without being compared to the original. Wrap this
/// refiner in an <see cref="Operators.ImprovementCheckingRefiner{TCandidate}"/> to keep the result only
/// where it improves the problem objective.
/// </para>
/// <para>
/// An expression the solver cannot fit is returned unchanged, as is one with no evolvable constants. An expression
/// using an operation that cannot be differentiated, or a variable the training data does not supply, throws instead.
/// </para>
/// <para>
/// Linear scaling stays an evaluation concern. The fit runs against raw targets even where the problem applies scaling
/// when it evaluates.
/// </para>
/// <para>
/// Described as constant optimization by Kommenda, Kronberger, Winkler, Affenzeller and Wagner (2013), Effects of
/// Constant Optimization by Nonlinear Least Squares Minimization in Symbolic Regression, Proceedings of the 15th
/// Annual Conference Companion on Genetic and Evolutionary Computation.
/// </para>
/// </remarks>
public sealed record NumericParameterFittingRefiner
    : SingleCandidateRefiner<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>
{
    /// <summary>
    /// The maximum number of Levenberg-Marquardt iterations spent on one candidate. Zero returns every candidate
    /// unchanged.
    /// </summary>
    public int MaximumIterations { get; init; } = 5;

    /// <summary>
    /// The data the parameters are fitted to. A <see langword="null"/> value fits to the problem's training data.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Set this to fit on a subset of the rows, which trades fitting accuracy for solver time. The subset is fixed for
    /// the lifetime of the configuration, so every candidate is fitted to the same rows.
    /// </para>
    /// <para>
    /// The problem still evaluates on its own training data, so fitting to a subset makes the refiner's objective
    /// differ from the problem's more sharply than it already does. Compose an
    /// <see cref="Operators.ImprovementCheckingRefiner{TCandidate}"/> around it to reject a fit that
    /// does not carry over.
    /// </para>
    /// <para>
    /// Being a dataset, this setting takes part in configuration equality by reference rather than by value.
    /// </para>
    /// <para>
    /// Data that does not supply a variable the expressions use is reported when the first affected candidate is
    /// refined, which never happens where a search space fixes every constant.
    /// </para>
    /// </remarks>
    public RegressionData? FittingData { get; init; }

    public static Parameter<NumericParameterFittingRefiner, int> MaximumIterationsParameter { get; } =
        new(nameof(MaximumIterations), static refiner => refiner.MaximumIterations, static (refiner, value) => refiner with { MaximumIterations = value });

    public static Parameter<NumericParameterFittingRefiner, RegressionData?> FittingDataParameter { get; } =
        new(nameof(FittingData), static refiner => refiner.FittingData, static (refiner, value) => refiner with { FittingData = value });

    public new static IReadOnlyList<IParameter> Parameters { get; } = [MaximumIterationsParameter, FittingDataParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override ExpressionTree RefineCandidate(ExpressionTree candidate, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, SymbolicRegressionProblem problem)
    {
        if (NumericParameterFitter.TryFit(candidate, FittingData ?? problem.TrainingData, MaximumIterations, out var fittedExpression, out var failure))
        {
            return fittedExpression;
        }

        // A solve that does not converge failed for this candidate alone, so it is left as it was. An undifferentiable
        // operation or an unbound variable follows from the search space and the data, so every affected candidate
        // fails the same way and reporting it once is what keeps a misconfigured run from looking like an unlucky one.
        return failure is NumericParameterFittingFailure.NumericalOptimization
            ? candidate
            : throw NumericParameterFitter.CreateException(failure, nameof(problem));
    }
}
