using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Data;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Problems.MachineLearning;
using HEAL.HeuristicLib.Random;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.MachineLearning;

public sealed class ConceptDriftRegressionSpecs
{
    [Fact]
    public void ExplicitConceptSequence_ControlsChangesAndExposesGroundTruth()
    {
        var random = RandomNumberGenerator.Create(42);
        var inputs = new DataFrame([
            new Series<double>("x1", random.NextDoubles(128)),
            new Series<double>("x2", random.NextDoubles(128))
        ]);
        var x1 = Variable("x1");
        var x2 = Variable("x2");
        var original = (x1 * x1 + x2).Build();
        var coefficientChange = (Constant(2) * x1 * x1 + x2).Build();
        var variableChange = (x2 * x2 + x1).Build();
        var structuralChange = (x1 * x2 + x1 + x2).Build();
        var searchSpace = new ExpressionTreeSearchSpace(40, 10, Symbols.MinimalOperations, ["x1", "x2"]);
        var instance = new DynamicRegressionInstance("explicit-concepts", inputs,
            [original, coefficientChange, variableChange, structuralChange], [0, 0, 1, 2, 3, 0],
            random.Fork(1).NextNormals(128, sigma: 0.1), new RegressionInstanceProvenance("explicit-example", "1", 42, []));
        using var problem = new ConceptDriftSymbolicRegressionProblem(instance, Metrics.MSE, searchSpace,
            epochSchedule: new EvaluationCountSchedule(500), updatePolicy: UpdatePolicy.AfterEachIteration);

        var evaluator = new ProblemEvaluator<ExpressionTree, ExpressionTreeSearchSpace, ConceptDriftSymbolicRegressionProblem>()
            .WithDynamicRelativeRegressionQuality(problem, new CurrentTargetProvider());

        evaluator.SourceProblem.ShouldBeSameAs(problem);
        problem.CurrentTarget.ShouldBeSameAs(original);
        // For a run, install problem.CreateIterationUpdateAspect(algorithm) as with other dynamic problems.
    }

    [Fact]
    public void BenchmarkInstance_CanBeArchivedAndUsedForIndependentRuns()
    {
        var generated = DynamicRegressionBenchmarks.CreateFriedmanVariableDrift(
            "friedman-variable-001", seed: 42, changeStrength: 0.5, epochsPerConcept: 3);
        var json = DynamicRegressionInstanceJson.Serialize(generated);
        // Persist json with File.WriteAllText, then load it with File.ReadAllText in a later experiment.
        var archived = DynamicRegressionInstanceJson.Deserialize(json);
        var searchSpace = new ExpressionTreeSearchSpace(100, 12, Symbols.AllOperations,
            archived.Inputs.Columns.Select(column => column.Name).ToArray());
        using var firstRun = new ConceptDriftSymbolicRegressionProblem(archived, Metrics.MSE, searchSpace);
        using var secondRun = new ConceptDriftSymbolicRegressionProblem(archived, Metrics.MSE, searchSpace);
        var algorithm = GeneticAlgorithm.For(firstRun, creator: new ProbabilisticTreeCreator(),
            crossover: new SubtreeCrossover(), mutator: new SubtreeMutator(),
            refiner: new NumericParameterFittingRefiner { MaximumIterations = 5 });

        firstRun.Instance.ShouldBeSameAs(secondRun.Instance);
        archived.Id.ShouldBe("friedman-variable-001");
        archived.ConceptSequence.Count.ShouldBe(6);
        algorithm.Refiner.ShouldBeOfType<NumericParameterFittingRefiner>();
    }

    [Fact]
    public void BenchmarkFamilies_ConfigureStructureDynamicsAndDistractorsSeparately()
    {
        var instance = DynamicRegressionBenchmarks.CreateOscillatoryProductDrift(
            "oscillatory-incremental-with-distractors", seed: 42, sampleCount: 32,
            noiseStandardDeviation: 1, changeStrength: 0.75, epochsPerConcept: 2,
            irrelevantFeatureCount: 10, transitionEpochs: 2);
        var archived = DynamicRegressionInstanceJson.Deserialize(DynamicRegressionInstanceJson.Serialize(instance));
        var space = new ExpressionTreeSearchSpace(127, 16,
            [Symbols.Addition, Symbols.Subtraction, Symbols.Multiplication, Symbols.Sine, Symbols.AnalyticQuotient],
            archived.Inputs.Columns.Select(column => column.Name).ToArray());
        using var problem = new ConceptDriftSymbolicRegressionProblem(archived, Metrics.MSE, space);
        var algorithm = GeneticAlgorithm.For(problem, creator: new ProbabilisticTreeCreator(),
            crossover: new SubtreeCrossover(), mutator: new SubtreeMutator(), refiner: new NumericParameterFittingRefiner());

        archived.Inputs.ColumnCount.ShouldBe(13);
        archived.ConceptSequence.Count.ShouldBe(8);
        algorithm.Refiner.ShouldBeOfType<NumericParameterFittingRefiner>();
    }

    private sealed class CurrentTargetProvider : IGroundTruthRegressorProvider<ConceptDriftSymbolicRegressionProblem>
    {
        public IRegressor GetGroundTruth(ConceptDriftSymbolicRegressionProblem problem) => problem.CurrentTarget.ToRegressor();
    }
}
