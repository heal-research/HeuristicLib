using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

/// <summary>What the relative quality of a nonzero value is when the best-known value is zero.</summary>
/// <remarks>An observed <see cref="double.NaN"/> stays <see cref="double.NaN"/> under every policy.</remarks>
public enum RelativeQualityZeroBestKnownPolicy
{
    SignedInfinity,
    Difference,
    NaN
}

/// <summary>
/// Normalizes the objective vectors produced by the child evaluator against a fixed best-known objective vector.
/// </summary>
[Configuration("RelativeQualityEvaluator")]
public sealed partial record RelativeQualityEvaluator<TCandidate>
    : WrappingOperator<Evaluation, TCandidate>
{
    /// <summary>
    /// Gets the best-known objective vector used as the normalization reference.
    /// </summary>
    [Parameter]
    public ObjectiveVector BestKnown { get; init; }

    /// <summary>
    /// The result for a nonzero value whose best-known value is zero:
    /// <see cref="RelativeQualityZeroBestKnownPolicy.SignedInfinity"/> gives infinity with the sign of the value,
    /// <see cref="RelativeQualityZeroBestKnownPolicy.Difference"/> the value itself and
    /// <see cref="RelativeQualityZeroBestKnownPolicy.NaN"/> no number.
    /// </summary>
    [Parameter]
    public RelativeQualityZeroBestKnownPolicy ZeroBestKnownPolicy { get; init; } = RelativeQualityZeroBestKnownPolicy.SignedInfinity;

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        context.RequireOneValuePerObjective(BestKnown, BestKnownParameter);
    }

    public RelativeQualityEvaluator(IOperator<Evaluation, TCandidate> childOperator, ObjectiveVector bestKnown)
        : base(childOperator)
    {
        BestKnown = bestKnown;
    }

    protected override IExecutor CreateExecutor<TRunSearchSpace, TRunProblem, TRunSearchState>(
        ResolutionScope<TCandidate, TRunSearchSpace, TRunProblem, TRunSearchState> scope)
    {
        var childEvaluator = scope.Resolve(ChildOperator);
        return new Executor(childEvaluator, BestKnown, ZeroBestKnownPolicy);
    }

    private sealed class Executor(IEvaluationExecutor<TCandidate> childEvaluator, ObjectiveVector bestKnown, RelativeQualityZeroBestKnownPolicy zeroBestKnownPolicy)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
            childEvaluator.Evaluate(candidates, random)
                .Select(objectiveVector => RelativeQuality.Normalize(objectiveVector, bestKnown, zeroBestKnownPolicy))
                .ToArray();
    }
}

public static class RelativeQualityEvaluator
{
    public static RelativeQualityEvaluator<TCandidate> Create<TCandidate>(
        IOperator<Evaluation, TCandidate> childEvaluator, ObjectiveVector bestKnown,
        RelativeQualityZeroBestKnownPolicy zeroBestKnownPolicy = RelativeQualityZeroBestKnownPolicy.SignedInfinity) =>
        new(childEvaluator, bestKnown) { ZeroBestKnownPolicy = zeroBestKnownPolicy };
}

public static class RelativeQuality
{
    private const double ZeroTolerance = 1e-12;

    public static ObjectiveVector Normalize(ObjectiveVector objective, ObjectiveVector bestKnown, RelativeQualityZeroBestKnownPolicy zeroBestKnownPolicy = RelativeQualityZeroBestKnownPolicy.SignedInfinity)
    {
        if (objective.Count != bestKnown.Count)
            throw new ArgumentException("Objective vector and best-known vector must have the same length.", nameof(bestKnown));

        var relativeValues = new double[objective.Count];
        for (var i = 0; i < relativeValues.Length; i++)
        {
            relativeValues[i] = Normalize(objective[i], bestKnown[i], zeroBestKnownPolicy);
        }

        return new ObjectiveVector(relativeValues);
    }

    private static double Normalize(double observed, double bestKnown, RelativeQualityZeroBestKnownPolicy zeroBestKnownPolicy)
    {
        // Guard both inputs first: NaN bestKnown would fail the tolerance check below, and CopySign reads the sign bit of NaN.
        if (double.IsNaN(observed) || double.IsNaN(bestKnown))
            return double.NaN;

        if (Math.Abs(bestKnown) > ZeroTolerance)
            return (observed - bestKnown) / Math.Abs(bestKnown);

        if (Math.Abs(observed) <= ZeroTolerance)
            return 0.0;

        return zeroBestKnownPolicy switch
        {
            RelativeQualityZeroBestKnownPolicy.SignedInfinity => Math.CopySign(double.PositiveInfinity, observed),
            RelativeQualityZeroBestKnownPolicy.Difference => observed,
            RelativeQualityZeroBestKnownPolicy.NaN => double.NaN,
            _ => throw new InvalidOperationException($"Unsupported zero best-known policy: {zeroBestKnownPolicy}.")
        };
    }
}

public static class RelativeQualityEvaluatorExtensions
{
    extension<TCandidate>(IOperator<Evaluation, TCandidate> evaluator)
    {
        public RelativeQualityEvaluator<TCandidate> ScaledToBestKnown(ObjectiveVector bestKnown) =>
            new(evaluator, bestKnown);

        public RelativeQualityEvaluator<TCandidate> ScaledToBestKnown(ObjectiveVector bestKnown, RelativeQualityZeroBestKnownPolicy zeroBestKnownPolicy) =>
            new(evaluator, bestKnown) { ZeroBestKnownPolicy = zeroBestKnownPolicy };
    }
}
