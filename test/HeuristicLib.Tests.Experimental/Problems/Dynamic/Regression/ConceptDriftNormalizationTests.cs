using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic.Regression;

public sealed class ConceptDriftNormalizationTests
{
    [Fact]
    public void GroundTruthNormalization_MatchesActualNoisyLossAcrossEpochs()
    {
        using var problem = CreateProblem([0.1, -0.2]);
        var raw = new ProblemEvaluator<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>();
        var normalized = raw.WithDynamicRelativeRegressionQuality(problem, new CurrentTargetProvider());
        var evaluator = ResolutionScope.Create().Resolve<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>(normalized);
        var original = problem.CurrentTarget;

        for (var epoch = 0; epoch < 3; epoch++)
        {
            var targetPredictions = problem.CurrentTarget.Evaluate(problem.CurrentData.Inputs);
            var reference = Metrics.MSE.Evaluate(targetPredictions, problem.CurrentData.Target.Values.Span);
            var candidateLoss = Metrics.MSE.Evaluate(original.Evaluate(problem.CurrentData.Inputs), problem.CurrentData.Target.Values.Span);
            reference.ShouldBe(0.025, 1e-12);
            evaluator.Evaluate([problem.CurrentTarget], TestRandoms.NoRandom, problem.SearchSpace, problem)[0][0].ShouldBe(0, 1e-12);
            evaluator.Evaluate([original], TestRandoms.NoRandom, problem.SearchSpace, problem)[0][0]
                .ShouldBe((candidateLoss - reference) / reference, 1e-10);
            problem.UpdateOnce();
        }
    }

    [Fact]
    public void GroundTruthNormalization_AllowsBetterThanReferenceFits()
    {
        using var problem = CreateProblem([0.25, 0.25]);
        var evaluator = new ProblemEvaluator<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>()
            .WithDynamicRelativeRegressionQuality(problem, new CurrentTargetProvider());
        var execution = ResolutionScope.Create().Resolve<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>(evaluator);
        var exactSampleFit = (Variable("x") + Constant(0.25)).Build();
        execution.Evaluate([exactSampleFit], TestRandoms.NoRandom, problem.SearchSpace, problem)[0][0].ShouldBe(-1, 1e-12);
    }

    [Theory]
    [InlineData(RelativeQualityZeroBestKnownPolicy.SignedInfinity)]
    [InlineData(RelativeQualityZeroBestKnownPolicy.Difference)]
    public void NoiselessNormalization_RequiresAnExplicitInterpretation(RelativeQualityZeroBestKnownPolicy policy)
    {
        using var problem = CreateProblem([0.0, 0.0]);
        var evaluator = new ProblemEvaluator<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>()
            .WithDynamicRelativeRegressionQuality(problem, new CurrentTargetProvider(), policy);
        var execution = ResolutionScope.Create().Resolve<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>(evaluator);
        execution.Evaluate([problem.CurrentTarget], TestRandoms.NoRandom, problem.SearchSpace, problem)[0][0].ShouldBe(0);
        var result = execution.Evaluate([Constant(0).Build()], TestRandoms.NoRandom, problem.SearchSpace, problem)[0][0];
        if (policy == RelativeQualityZeroBestKnownPolicy.SignedInfinity)
            double.IsPositiveInfinity(result).ShouldBeTrue();
        else
            result.ShouldBe(2.5, 1e-12); // Raw MSE fallback; this is not a dimensionless relative loss.
    }

    private static ConceptDriftSymbolicRegressionProblem CreateProblem(double[] noise)
    {
        var instance = new DynamicRegressionInstance("normalization", new DataFrame([new Series<double>("x", [1.0, 2.0])]),
            [Variable("x").Build(), (Constant(2) * Variable("x")).Build()], [0, 1], noise,
            new RegressionInstanceProvenance("test", "1", null, []));
        return new ConceptDriftSymbolicRegressionProblem(instance, Metrics.MSE,
            new ExpressionTreeSearchSpace(31, 8, Symbols.MinimalOperations, ["x"]), updatePolicy: UpdatePolicy.AfterEachIteration);
    }

    private sealed class CurrentTargetProvider : IGroundTruthRegressorProvider<ConceptDriftSymbolicRegressionProblem>
    {
        public IRegressor GetGroundTruth(ConceptDriftSymbolicRegressionProblem problem) => problem.CurrentTarget.ToRegressor();
    }
}
