using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems.Dynamic;

/// <summary>
/// Supplies the ground-truth regressor for the current epoch of a dynamic regression problem.
/// </summary>
public interface IGroundTruthRegressorProvider<in TProblem>
{
    IRegressor GetGroundTruth(TProblem problem);
}

/// <summary>Normalizes regression loss against the ground-truth regressor on the current epoch's data.</summary>
/// <remarks>
/// Each child evaluation batch must remain within one epoch. Defer environment changes to iteration boundaries
/// when evaluating populations. A zero reference loss follows the explicitly selected zero-loss policy; the
/// difference policy returns unscaled loss rather than a dimensionless ratio. No lower bound is imposed.
/// </remarks>
public sealed record DynamicRelativeQualityRegressionEvaluator<TCandidate, TSearchSpace, TProblem>
    : Evaluator<TCandidate, TSearchSpace, TProblem>, IOperatorContract<TCandidate>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : DynamicRegressionProblem<TProblem, TCandidate, TSearchSpace>
{
    public IOperator<Evaluation, TCandidate> ChildEvaluator { get; init; }
    public IGroundTruthRegressorProvider<TProblem> GroundTruthProvider { get; init; }
    public RelativeQualityZeroBestKnownPolicy ZeroGroundTruthLossPolicy { get; init; } = RelativeQualityZeroBestKnownPolicy.SignedInfinity;
    public bool? Ensures(ICandidateInvariant<TCandidate> invariant) => OperatorContractComposition.Ensures([ChildEvaluator], invariant);
    public ValueArray<ICandidateInvariant<TCandidate>> Requires => OperatorContractComposition.Requires<TCandidate>([ChildEvaluator]);

    public DynamicRelativeQualityRegressionEvaluator(IOperator<Evaluation, TCandidate> childEvaluator, TProblem problem, IGroundTruthRegressorProvider<TProblem> groundTruthProvider)
    {
        ChildEvaluator = childEvaluator;
        GroundTruthProvider = groundTruthProvider;
    }
    public static Parameter<DynamicRelativeQualityRegressionEvaluator<TCandidate, TSearchSpace, TProblem>, IOperator<Evaluation, TCandidate>> ChildEvaluatorParameter { get; } =
        new(nameof(ChildEvaluator), static evaluator => evaluator.ChildEvaluator, static (evaluator, value) => evaluator with { ChildEvaluator = value });
    public static Parameter<DynamicRelativeQualityRegressionEvaluator<TCandidate, TSearchSpace, TProblem>, IGroundTruthRegressorProvider<TProblem>> GroundTruthProviderParameter { get; } =
        new(nameof(GroundTruthProvider), static evaluator => evaluator.GroundTruthProvider, static (evaluator, value) => evaluator with { GroundTruthProvider = value });
    public static Parameter<DynamicRelativeQualityRegressionEvaluator<TCandidate, TSearchSpace, TProblem>, RelativeQualityZeroBestKnownPolicy> ZeroGroundTruthLossPolicyParameter { get; } =
        new(nameof(ZeroGroundTruthLossPolicy), static evaluator => evaluator.ZeroGroundTruthLossPolicy, static (evaluator, value) => evaluator with { ZeroGroundTruthLossPolicy = value });
    public static IReadOnlyList<IParameter> Parameters { get; } = [ChildEvaluatorParameter, GroundTruthProviderParameter, ZeroGroundTruthLossPolicyParameter];
    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    protected override IEvaluationExecutor<TCandidate> CreateExecutor<TSearchState>(ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        if (scope.Problem.PredictionMetrics.Length != scope.Problem.Objective.Directions.Length)
            throw new InvalidOperationException("Dynamic relative regression quality requires every objective to be a regression prediction metric.");
        return new Executor(scope.Resolve(ChildEvaluator), scope.Problem, GroundTruthProvider, ZeroGroundTruthLossPolicy);
    }

    private sealed class Executor(IEvaluationExecutor<TCandidate> child, TProblem problem,
        IGroundTruthRegressorProvider<TProblem> groundTruthProvider, RelativeQualityZeroBestKnownPolicy policy)
        : EvaluationExecutor<TCandidate>
    {
        private int epoch = -1;
        private ObjectiveVector? groundTruthLoss;
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
        {
            var objectives = child.Evaluate(candidates, random);
            if (epoch != problem.CurrentEpoch)
            {
                var data = problem.CurrentData;
                var predictions = new double[data.RowCount];
                groundTruthProvider.GetGroundTruth(problem).Predict(data.Inputs, predictions);
                groundTruthLoss = new ObjectiveVector(problem.PredictionMetrics.Select(metric => metric.Evaluate(predictions, data.Target.Values.Span)).ToArray());
                epoch = problem.CurrentEpoch;
            }
            return objectives.Select(objective => RelativeQuality.Normalize(objective, groundTruthLoss!, policy)).ToArray();
        }
    }
}

public static class DynamicRelativeQualityRegressionEvaluator
{
    public static DynamicRelativeQualityRegressionEvaluator<TCandidate, TSearchSpace, TProblem> Create<TCandidate, TSearchSpace, TProblem>(IOperator<Evaluation, TCandidate> childEvaluator, DynamicRegressionProblem<TProblem, TCandidate, TSearchSpace> problem, IGroundTruthRegressorProvider<TProblem> groundTruthProvider)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicRegressionProblem<TProblem, TCandidate, TSearchSpace> => new(childEvaluator, (TProblem)problem, groundTruthProvider);
}

public static class DynamicRelativeQualityRegressionEvaluatorExtensions
{
    public static DynamicRelativeQualityRegressionEvaluator<TCandidate, TSearchSpace, TProblem> WithDynamicRelativeRegressionQuality<TCandidate, TSearchSpace, TProblem>(this IOperator<Evaluation, TCandidate> evaluator, DynamicRegressionProblem<TProblem, TCandidate, TSearchSpace> problem, IGroundTruthRegressorProvider<TProblem> groundTruthProvider)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicRegressionProblem<TProblem, TCandidate, TSearchSpace> => new(evaluator, (TProblem)problem, groundTruthProvider);

    public static DynamicRelativeQualityRegressionEvaluator<TCandidate, TSearchSpace, TProblem> WithDynamicRelativeRegressionQuality<TCandidate, TSearchSpace, TProblem>(this IOperator<Evaluation, TCandidate> evaluator, DynamicRegressionProblem<TProblem, TCandidate, TSearchSpace> problem, IGroundTruthRegressorProvider<TProblem> groundTruthProvider, RelativeQualityZeroBestKnownPolicy zeroGroundTruthLossPolicy)
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicRegressionProblem<TProblem, TCandidate, TSearchSpace> => new(evaluator, (TProblem)problem, groundTruthProvider) { ZeroGroundTruthLossPolicy = zeroGroundTruthLossPolicy };
}
