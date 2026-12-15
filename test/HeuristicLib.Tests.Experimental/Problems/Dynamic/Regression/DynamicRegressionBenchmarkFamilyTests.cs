using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Problems.MachineLearning;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic.Regression;

public sealed class DynamicRegressionBenchmarkFamilyTests
{
    [Theory]
    [InlineData("oscillatory-product")]
    [InlineData("saturating-interaction")]
    public void TargetCatalog_MatchesDocumentedFunctionsAndSurvivesJsonRoundTrip(string family)
    {
        var instance = Create(family);
        var restored = DynamicRegressionInstanceJson.Deserialize(DynamicRegressionInstanceJson.Serialize(instance));
        var columns = instance.Inputs.Columns.Cast<Series<double>>().Select(column => column.Values.ToArray()).ToArray();
        var original = instance.Targets[0].Evaluate(instance.Inputs);
        var changed = instance.Targets[1].Evaluate(instance.Inputs);
        for (var row = 0; row < instance.Inputs.RowCount; row++)
        {
            var x1 = columns[0][row];
            var x2 = columns[1][row];
            var x3 = columns[2][row];
            var x4 = columns[3][row];
            var expectedOriginal = family == "oscillatory-product"
                ? 5 * Math.Sin(2 * Math.PI * x1) * Math.Sin(2 * Math.PI * x2) + 2 * x3
                : 10 * x1 * x2 / Math.Sqrt(1 + 9 * x3 * x3) + 5 * x4;
            var expectedChanged = family == "oscillatory-product"
                ? 5 * Math.Sin(2 * Math.PI * x2) * Math.Sin(2 * Math.PI * x3) + 2 * x1
                : 10 * x3 * x4 / Math.Sqrt(1 + 9 * x1 * x1) + 5 * x2;
            original[row].ShouldBe(expectedOriginal, 1e-12);
            changed[row].ShouldBe(expectedChanged, 1e-12);
        }
        original.ShouldNotBe(changed);
        for (var target = 0; target < instance.Targets.Count; target++)
            restored.Targets[target].Evaluate(restored.Inputs).ShouldBe(instance.Targets[target].Evaluate(instance.Inputs));

        var space = new ExpressionTreeSearchSpace(127, 16,
            [Symbols.Addition, Symbols.Subtraction, Symbols.Multiplication, Symbols.Sine, Symbols.AnalyticQuotient],
            instance.Inputs.Columns.Select(column => column.Name).ToArray());
        using var problem = new ConceptDriftSymbolicRegressionProblem(instance, Metrics.MSE, space);
        var refiner = new NumericParameterFittingRefiner { MaximumIterations = 1 };
        var fitted = refiner.RefineCandidate(instance.Targets[0], TestRandoms.NoRandom, space, problem);
        fitted.Evaluate(instance.Inputs).ShouldAllBe(value => double.IsFinite(value));
    }

    [Theory]
    [InlineData("friedman")]
    [InlineData("oscillatory-product")]
    [InlineData("saturating-interaction")]
    public void IrrelevantFeatures_DoNotChangeRelevantInputsTargetsOrNoise(string family)
    {
        var plain = Create(family, irrelevantFeatures: 0);
        var distractors = Create(family, irrelevantFeatures: 7);
        distractors.Inputs.ColumnCount.ShouldBe(plain.Inputs.ColumnCount + 7);
        for (var column = 0; column < plain.Inputs.ColumnCount; column++)
            distractors.Inputs.Get<double>($"x{column + 1}").Values.ToArray()
                .ShouldBe(plain.Inputs.Get<double>($"x{column + 1}").Values.ToArray());
        distractors.Noise.ShouldBe(plain.Noise);
        for (var target = 0; target < plain.Targets.Count; target++)
        {
            distractors.Targets[target].Evaluate(distractors.Inputs).ShouldBe(plain.Targets[target].Evaluate(plain.Inputs));
            distractors.Targets[target].TraversePreOrder().OfType<VariableExpressionNode>()
                .ShouldAllBe(node => plain.Inputs.Columns.Any(column => column.Name == node.VariableName));
        }
    }

    [Theory]
    [InlineData("friedman")]
    [InlineData("oscillatory-product")]
    [InlineData("saturating-interaction")]
    public void IncrementalTransitions_InterpolateFunctionsAndReturnAlongTheSamePath(string family)
    {
        var instance = Create(family, transitionEpochs: 2, strength: 0.4);
        instance.ConceptSequence.ToArray().ShouldBe([0, 0, 2, 3, 1, 1, 3, 2]);
        var original = instance.Targets[0].Evaluate(instance.Inputs);
        var changed = instance.Targets[1].Evaluate(instance.Inputs);
        for (var target = 2; target < 4; target++)
        {
            var weight = (target - 1) / 3.0;
            var expected = original.Zip(changed, (a, b) => (1 - weight) * a + weight * b).ToArray();
            var predictions = instance.Targets[target].Evaluate(instance.Inputs);
            for (var row = 0; row < expected.Length; row++)
                predictions[row].ShouldBe(expected[row], 1e-12);
        }
        var provenance = instance.Provenance.Parameters.ToDictionary(parameter => parameter.Name, parameter => parameter.Value);
        provenance["transitionEpochs"].ShouldBe("2");
        provenance["irrelevantFeatureCount"].ShouldBe("5");
    }

    [Theory]
    [InlineData("friedman")]
    [InlineData("oscillatory-product")]
    [InlineData("saturating-interaction")]
    public void StrengthZero_IsAStationaryControlEvenDuringTransitions(string family)
    {
        var instance = Create(family, transitionEpochs: 2, strength: 0);
        var expected = instance.Targets[0].Evaluate(instance.Inputs);
        foreach (var target in instance.Targets)
            target.Evaluate(instance.Inputs).ShouldBe(expected);
    }

    [Fact]
    public void InvalidCounts_AreRejectedBeforeAllocation()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Create("friedman", irrelevantFeatures: -1));
        Should.Throw<ArgumentOutOfRangeException>(() => Create("oscillatory-product", transitionEpochs: -1));
        Should.Throw<ArgumentOutOfRangeException>(() => Create("saturating-interaction", irrelevantFeatures: int.MaxValue));
        Should.Throw<ArgumentOutOfRangeException>(() => Create("friedman", transitionEpochs: int.MaxValue));
    }

    private static DynamicRegressionInstance Create(string family, int irrelevantFeatures = 5, int transitionEpochs = 0, double strength = 1) =>
        family switch
        {
            "friedman" => DynamicRegressionBenchmarks.CreateFriedmanVariableDrift("test", 42, 32, 0.2, strength, 2, irrelevantFeatures, transitionEpochs),
            "oscillatory-product" => DynamicRegressionBenchmarks.CreateOscillatoryProductDrift("test", 42, 32, 0.2, strength, 2, irrelevantFeatures, transitionEpochs),
            "saturating-interaction" => DynamicRegressionBenchmarks.CreateSaturatingInteractionDrift("test", 42, 32, 0.2, strength, 2, irrelevantFeatures, transitionEpochs),
            _ => throw new ArgumentOutOfRangeException(nameof(family))
        };
}
