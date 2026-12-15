using System.Text.Json;
using System.Text.Json.Nodes;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.Problems.Dynamic.Regression;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic.Regression;

public sealed class DynamicRegressionInstanceTests
{
    [Fact]
    public void JsonRoundTrip_PreservesEveryEpochsLabelsAndCandidateLosses()
    {
        var instance = DynamicRegressionBenchmarks.CreateFriedmanVariableDrift("round-trip", 17, 32, 0.3, 0.7, 2);
        var json = DynamicRegressionInstanceJson.Serialize(instance);
        var loaded = DynamicRegressionInstanceJson.Deserialize(json);
        DynamicRegressionInstanceJson.Serialize(loaded).ShouldBe(json);
        var space = new ExpressionTreeSearchSpace(100, 20, Symbols.AllOperations,
            instance.Inputs.Columns.Select(column => column.Name).ToArray());
        using var original = new ConceptDriftSymbolicRegressionProblem(instance, Metrics.MSE, space);
        using var restored = new ConceptDriftSymbolicRegressionProblem(loaded, Metrics.MSE, space);

        for (var epoch = 0; epoch <= instance.ConceptSequence.Count; epoch++)
        {
            original.CurrentData.Target.Values.ToArray().ShouldBe(restored.CurrentData.Target.Values.ToArray());
            foreach (var candidate in instance.Targets)
                original.Evaluate([candidate], TestRandoms.NoRandom)[0][0]
                    .ShouldBe(restored.Evaluate([candidate], TestRandoms.NoRandom)[0][0]);
            original.UpdateOnce();
            restored.UpdateOnce();
        }
    }

    [Fact]
    public void JsonRoundTrip_PreservesStandardOperationPredictionSemantics()
    {
        var inputs = new DataFrame([new Series<double>("x", [1.0, 2.0])]);
        var targets = Symbols.AllOperations.Select(symbol => Apply(symbol,
            Enumerable.Repeat(Constant(2), symbol.Arity).ToArray()).Build()).ToArray();
        var instance = new DynamicRegressionInstance("operations", inputs, targets,
            Enumerable.Range(0, targets.Length).ToArray(), [0.0, 0.0], new RegressionInstanceProvenance("test", "1", null, []));
        var loaded = DynamicRegressionInstanceJson.Deserialize(DynamicRegressionInstanceJson.Serialize(instance));
        for (var i = 0; i < targets.Length; i++)
        {
            var expected = new double[2];
            var actual = new double[2];
            targets[i].Evaluate(inputs, expected);
            loaded.Targets[i].Evaluate(inputs, actual);
            actual.ShouldBe(expected);
        }
    }

    [Fact]
    public void Instance_SnapshotsSuppliedNoiseAndSequence()
    {
        var inputs = new DataFrame([new Series<double>("x", [1.0])]);
        var noise = new[] { 0.1 };
        var sequence = new[] { 0 };
        var targets = new[] { Variable("x").Build() };
        var instance = new DynamicRegressionInstance("snapshot", inputs, targets, sequence, noise,
            new RegressionInstanceProvenance("test", "1", null, []));
        noise[0] = 42;
        sequence[0] = 999;
        targets[0] = Constant(123).Build();
        instance.Noise[0].ShouldBe(0.1);
        instance.ConceptSequence[0].ShouldBe(0);
        instance.Targets[0].ShouldNotBeSameAs(targets[0]);
    }

    [Fact]
    public void Json_RejectsUnknownSchemaOperationsAndNullCollections()
    {
        var json = DynamicRegressionInstanceJson.Serialize(DynamicRegressionBenchmarks.CreateFriedmanStationary("test", 1, 4));
        Should.Throw<JsonException>(() => DynamicRegressionInstanceJson.Deserialize(json.Replace("\"schemaVersion\": 1", "\"schemaVersion\": 99")));
        Should.Throw<JsonException>(() => DynamicRegressionInstanceJson.Deserialize(json.Replace("\"operation\": \"sin\"", "\"operation\": \"unknown\"")));
        var document = JsonNode.Parse(json)!.AsObject();
        document["conceptSequence"] = null;
        Should.Throw<JsonException>(() => DynamicRegressionInstanceJson.Deserialize(document.ToJsonString()));
        document.Remove("conceptSequence");
        Should.Throw<JsonException>(() => DynamicRegressionInstanceJson.Deserialize(document.ToJsonString()));
    }

    [Fact]
    public void Instance_RejectsInvalidReferencesAndNoise()
    {
        var input = new DataFrame([new Series<double>("x", [1.0])]);
        var provenance = new RegressionInstanceProvenance("test", "1", null, []);
        Should.Throw<ArgumentException>(() => new DynamicRegressionInstance("bad", input, [Variable("x").Build()], [1], [0.0], provenance));
        Should.Throw<ArgumentException>(() => new DynamicRegressionInstance("bad", input, [Variable("x").Build()], [0], [double.NaN], provenance));
        Should.Throw<ArgumentException>(() => new DynamicRegressionInstance("bad", input, [Constant(double.PositiveInfinity).Build()], [0], [0.0], provenance));
    }

    [Fact]
    public void Benchmarks_ReproduceInstancesAndControlStrengthAndPersistence()
    {
        var first = DynamicRegressionBenchmarks.CreatePolynomialStructuralDrift("test", 42, 16, 0.1, 0, 3);
        var second = DynamicRegressionBenchmarks.CreatePolynomialStructuralDrift("test", 42, 16, 0.1, 0, 3);
        DynamicRegressionInstanceJson.Serialize(first).ShouldBe(DynamicRegressionInstanceJson.Serialize(second));
        first.ConceptSequence.ToArray().ShouldBe([0, 0, 0, 1, 1, 1]);
        var predictions = new double[16];
        var changed = new double[16];
        first.Targets[0].Evaluate(first.Inputs, predictions);
        first.Targets[1].Evaluate(first.Inputs, changed);
        changed.ShouldBe(predictions);
        Should.Throw<ArgumentOutOfRangeException>(() => DynamicRegressionBenchmarks.CreateFriedmanVariableDrift("bad", 1, changeStrength: 2));
        Should.Throw<ArgumentOutOfRangeException>(() => DynamicRegressionBenchmarks.CreatePolynomialStructuralDrift("bad", 1, epochsPerConcept: 0));
    }
}
