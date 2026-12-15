using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Problems.MachineLearning;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic.Regression;

public sealed class DynamicNumericParameterFittingTests
{
    [Fact]
    public void Refiner_ReadsActiveTrainingDataForEveryFit()
    {
        using var problem = CreateProblem();
        var source = new NumericParameterFittingRefiner { MaximumIterations = 30 };
        var refiner = ResolutionScope.Create().Resolve<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>(source);
        var original = (Constant(0.4) * Variable("x") + Constant(0.2)).Build(problem.SearchSpace);
        var first = refiner.Refine([original], TestRandoms.NoRandom, problem.SearchSpace, problem)[0];
        Metrics.MSE.Evaluate(first.Evaluate(problem.CurrentData.Inputs), problem.CurrentData.Target.Values.Span).ShouldBeLessThan(1e-8);
        var oldData = ((IRegressionProblem<ExpressionTree, ExpressionTreeSearchSpace>)problem).TrainingData;

        problem.UpdateOnce();
        ((IRegressionProblem<ExpressionTree, ExpressionTreeSearchSpace>)problem).TrainingData.ShouldBeSameAs(problem.CurrentData);
        problem.CurrentData.ShouldNotBeSameAs(oldData);
        var second = refiner.Refine([first], TestRandoms.NoRandom, problem.SearchSpace, problem)[0];
        Metrics.MSE.Evaluate(second.Evaluate(problem.CurrentData.Inputs), problem.CurrentData.Target.Values.Span).ShouldBeLessThan(1e-8);
        original.Evaluate(problem.CurrentData.Inputs)[0].ShouldBe(0.2, 1e-12);
        first.Evaluate(problem.CurrentData.Inputs)[0].ShouldBe(1, 1e-5);
        second.Evaluate(problem.CurrentData.Inputs)[0].ShouldBe(4, 1e-5);
    }

    [Fact]
    public void EpochReevaluation_PersistsNewlyFittedSurvivors()
    {
        using var problem = CreateProblem();
        var evaluator = new ProblemEvaluator<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>();
        var interceptor = new ReevaluationInterceptor<ExpressionTree, ExpressionTreeSearchSpace,
            ConceptDriftSymbolicRegressionProblem, PopulationState<ExpressionTree>>(evaluator, problem)
        {
            Refiner = new NumericParameterFittingRefiner { MaximumIterations = 30 }
        };
        var execution = ResolutionScope.Create().Resolve<ExpressionTree, ExpressionTreeSearchSpace,
            ConceptDriftSymbolicRegressionProblem, PopulationState<ExpressionTree>>(interceptor);
        var candidate = (Constant(2) * Variable("x") + Constant(1)).Build(problem.SearchSpace);
        var state = Population.From([EvaluatedCandidate.From(candidate, new ObjectiveVector(0.0))]).ToPopulationState();
        problem.UpdateOnce();

        var refreshed = execution.Transform(state, null, TestRandoms.NoRandom, problem.SearchSpace, problem);
        var survivor = refreshed.Population.Single();
        survivor.Candidate.ShouldNotBeSameAs(candidate);
        survivor.Candidate.Evaluate(problem.CurrentData.Inputs)[0].ShouldBe(4, 1e-5);
        survivor.ObjectiveVector[0].ShouldBeLessThan(1e-8);
        execution.Transform(refreshed, state, TestRandoms.NoRandom, problem.SearchSpace, problem).ShouldBeSameAs(refreshed);
    }

    [Fact]
    public void ExplicitFittingData_RemainsAnIntentionalFixedOverride()
    {
        using var problem = CreateProblem();
        var pinned = problem.CurrentData;
        var source = new NumericParameterFittingRefiner { MaximumIterations = 30, FittingData = pinned };
        var refiner = ResolutionScope.Create().Resolve<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>(source);
        problem.UpdateOnce();
        var result = refiner.Refine([(Constant(0.4) * Variable("x") + Constant(0.2)).Build(problem.SearchSpace)],
            TestRandoms.NoRandom, problem.SearchSpace, problem)[0];
        Metrics.MSE.Evaluate(result.Evaluate(pinned.Inputs), pinned.Target.Values.Span).ShouldBeLessThan(1e-8);
        Metrics.MSE.Evaluate(result.Evaluate(problem.CurrentData.Inputs), problem.CurrentData.Target.Values.Span).ShouldBeGreaterThan(1);
    }

    private static ConceptDriftSymbolicRegressionProblem CreateProblem()
    {
        var instance = new DynamicRegressionInstance("changing-linear", new DataFrame([new Series<double>("x", [0.0, 1.0, 2.0, 3.0])]),
            [(Constant(2) * Variable("x") + Constant(1)).Build(), (Constant(-3) * Variable("x") + Constant(4)).Build()],
            [0, 1], [0.0, 0.0, 0.0, 0.0], new RegressionInstanceProvenance("test", "1", null, []));
        return new ConceptDriftSymbolicRegressionProblem(instance, Metrics.MSE,
            new ExpressionTreeSearchSpace(31, 8, Symbols.MinimalOperations, ["x"]), updatePolicy: UpdatePolicy.AfterEachIteration);
    }
}
