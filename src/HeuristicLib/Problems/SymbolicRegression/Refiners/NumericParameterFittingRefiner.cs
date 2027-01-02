using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>
/// Fits the numeric parameters of an expression to the problem's training data by nonlinear least squares, and returns
/// the expression rebuilt with the fitted values.
/// </summary>
/// <remarks>
/// <para>
/// The fit changes the <see cref="double"/> parameters of the expression, which <c>GetParameters</c> lists. A parameter
/// that several occurrences share is fitted as one number. Integers and parameters whose bounds are equal stay as they
/// are. PySR and HeuristicLab call this constant optimization.
/// </para>
/// <para>
/// The fit minimizes the mean squared error against the raw training targets, which need not be the problem's
/// configured objective. The fitted expression is therefore returned without being compared to the original. Wrap this
/// refiner in an <see cref="HEAL.HeuristicLib.Composition.ImprovementCheckingOperator{TOperation, TCandidate}"/> to keep the result only
/// where it improves the problem objective.
/// </para>
/// <para>
/// An expression the solver cannot fit is returned unchanged, as is one with no parameter to fit. That includes an
/// expression in which a fitted parameter influences an operation without a derivative, such as
/// <see cref="Symbols.Floor"/>. The solver does not know the bounds of the parameters, so the expression also stays
/// unchanged if a fitted value violates them. The same applies to an expression with an <see cref="int"/> result, which
/// changes only in steps. The refiner throws if the expression does not give one number per row or if the data does not
/// supply a variable.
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
    : Refiner<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem>
{
    /// <summary>
    /// The maximum number of Levenberg-Marquardt iterations spent on one candidate. The expected value is
    /// positive.
    /// </summary>
    /// <remarks>Zero returns every candidate unchanged. Validation rejects a negative value.</remarks>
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
    /// <see cref="HEAL.HeuristicLib.Composition.ImprovementCheckingOperator{TOperation, TCandidate}"/> around it to reject a fit that
    /// does not carry over.
    /// </para>
    /// <para>
    /// Being a dataset, this setting takes part in configuration equality by reference rather than by value.
    /// </para>
    /// <para>
    /// Validation rejects data without rows, and data that does not supply every variable of a search space whose
    /// expressions can combine a variable with a number to fit. Left unset, it rejects a problem whose training data has no rows.
    /// </para>
    /// </remarks>
    public RegressionData? FittingData { get; init; }

    /// <summary>The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for <see cref="ParallelOptions.MaxDegreeOfParallelism"/>.</summary>
    public int MaxDegreeOfParallelism { get; init; } = 1;

    public static Parameter<NumericParameterFittingRefiner, int> MaximumIterationsParameter { get; } =
        new(nameof(MaximumIterations), static refiner => refiner.MaximumIterations, static (refiner, value) => refiner with { MaximumIterations = value });

    public static Parameter<NumericParameterFittingRefiner, RegressionData?> FittingDataParameter { get; } =
        new(nameof(FittingData), static refiner => refiner.FittingData, static (refiner, value) => refiner with { FittingData = value }) { IsNullable = true };

    public static Parameter<NumericParameterFittingRefiner, int> MaxDegreeOfParallelismParameter { get; } =
        new(nameof(MaxDegreeOfParallelism), static refiner => refiner.MaxDegreeOfParallelism, static (refiner, value) => refiner with { MaxDegreeOfParallelism = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [MaximumIterationsParameter, FittingDataParameter, MaxDegreeOfParallelismParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.Require(MaximumIterations >= 0, MaximumIterationsParameter, "must not be negative");
        context.Require(BatchExecution.IsValidMaxDegreeOfParallelism(MaxDegreeOfParallelism), MaxDegreeOfParallelismParameter, "must be positive or -1");
        if (FittingData is null)
        {
            // The problem has checked its training data against the search space's variables, but not its rows.
            if (context.Problem is SymbolicRegressionProblem problem)
                context.Require(problem.TrainingData.RowCount > 0, FittingDataParameter, "must be set, because the problem's training data has no rows");
            return;
        }

        context.Require(FittingData.RowCount > 0, FittingDataParameter, "must contain at least one row");
        // Fitting reads a variable only in an expression that also holds a number to fit.
        if (MaximumIterations > 0 && context.SearchSpace is ExpressionTreeSearchSpace searchSpace && CombinesVariableAndFittableNumber(searchSpace))
        {
            var mismatches = (searchSpace.Inputs ?? searchSpace.VariableSchema).FindMismatches(FittingData.Inputs);
            context.Require(
                mismatches.IsEmpty,
                FittingDataParameter,
                $"must supply the variables of the search space. {string.Join(" ", mismatches)}");
        }
    }

    // The number is either a terminal, beside the variable below an operation with two children, or inside a function applied to the variable.
    private static bool CombinesVariableAndFittableNumber(ExpressionTreeSearchSpace searchSpace)
    {
        if (searchSpace.MaximumDepth < 2)
            return false;

        var branches = searchSpace.Symbols.Where(symbol => symbol.Arity > 0 && symbol.Arity < searchSpace.MaximumLength).ToArray();
        return branches.OfType<FunctionSymbol>().Any(function => function.LocalParameters.Any(parameter => NumericParameterFitter.IsFittable(parameter.Declaration)))
            || (branches.Any(symbol => symbol.Arity >= 2)
                && searchSpace.Symbols.OfType<ParameterSymbol>().Any(NumericParameterFitter.IsFittable));
    }

    protected override IRefinementExecutor<ExpressionTree> CreateExecutor<TRunSearchState>(ResolutionScope<ExpressionTree, ExpressionTreeSearchSpace, SymbolicRegressionProblem, TRunSearchState> scope) =>
        new Executor(this, scope.Problem, scope.CancellationToken);

    /// <summary>Fits one expression. Canceling the token ends the fit with an <see cref="OperationCanceledException"/>.</summary>
    public ExpressionTree RefineCandidate(ExpressionTree candidate, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, SymbolicRegressionProblem problem, CancellationToken cancellationToken = default)
    {
        if (NumericParameterFitter.TryFit(candidate, FittingData ?? problem.TrainingData, MaximumIterations, out var fittedExpression, out var failure, cancellationToken))
        {
            return fittedExpression;
        }

        // A solve that does not converge, an operation without a derivative and an integer result concern this candidate
        // alone, so it is left as it was. A missing variable or another unsuitable type follows from the search space and the data, so every affected
        // candidate fails the same way and reporting it keeps a misconfigured run from looking like an unlucky one.
        if (failure is NumericParameterFittingFailure.NumericalOptimization or NumericParameterFittingFailure.Compilation)
            return candidate;
        if (failure is NumericParameterFittingFailure.UnsuitableResult(var type) && type == new ExpressionType(DType.Int32))
            return candidate;

        throw NumericParameterFitter.CreateException(failure, FittingData is null ? nameof(problem) : nameof(FittingData));
    }

    /// <summary>Fits every expression as <see cref="RefineCandidate"/> does.</summary>
    public IReadOnlyList<ExpressionTree> Refine(IReadOnlyList<ExpressionTree> candidates, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace, SymbolicRegressionProblem problem, CancellationToken cancellationToken = default)
    {
        return BatchExecution.Execute(
            candidates,
            (refiner: this, searchSpace, problem, cancellationToken),
            static (candidate, itemRandom, state) => state.refiner.RefineCandidate(candidate, itemRandom, state.searchSpace, state.problem, state.cancellationToken),
            random,
            MaxDegreeOfParallelism,
            cancellationToken);
    }

    // The single-candidate base checks the token only between candidates. This executor can cancel one fit.
    private sealed class Executor(NumericParameterFittingRefiner configuration, SymbolicRegressionProblem problem, CancellationToken cancellationToken) : RefinementExecutor<ExpressionTree>
    {
        public override IReadOnlyList<ExpressionTree> Refine(IReadOnlyList<ExpressionTree> candidates, IRandomNumberGenerator random) => configuration.Refine(candidates, random, problem.SearchSpace, problem, cancellationToken);
    }
}
