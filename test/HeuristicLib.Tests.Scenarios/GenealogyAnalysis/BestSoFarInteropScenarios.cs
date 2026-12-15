using HEAL.HeuristicLib.PythonInterop;

namespace HEAL.HeuristicLib.Tests.Scenarios.GenealogyAnalysis;

public sealed class BestSoFarInteropScenarios
{
    [Fact]
    public void SingleAndRepeatedRuns_EvaluateTheRequestedBenchmarkInstance()
    {
        var settings = new TestFunctionExperimentParameters
        {
            Problem = 2,
            Instance = 3,
            Dimension = 2,
            Iterations = 1,
            PopulationSize = 4,
            TrackPopulations = true,
            Seed = 42
        };
        var requested = ProblemGeneration.CreateTestFunctionProblem(2, 2, 3);

        var single = PythonGenealogyAnalysis.RunTestFunctionConfigurable("", settings);
        var repeated = PythonGenealogyAnalysis.RunTestFunctionConfigurable("", settings, repetitions: 2);

        repeated.Length.ShouldBe(2);
        foreach (var run in repeated.Prepend(single))
        {
            var population = run.AllPopulations.ShouldHaveSingleItem();
            population.Count.ShouldBe(4);
            foreach (var candidate in population)
            {
                candidate.Candidate.Count.ShouldBe(2);
                candidate.ObjectiveVector.ShouldBe(requested.TestFunction.Evaluate(candidate.Candidate));
            }
        }
    }

    [Fact]
    public void TestFunctionResultIncludesTheBestSoFarCurve()
    {
        var result = PythonGenealogyAnalysis.RunTestFunctionConfigurable("", new TestFunctionExperimentParameters
        {
            AlgorithmName = "ga",
            Problem = 1,
            Dimension = 2,
            Iterations = 3,
            PopulationSize = 8,
            Elites = 0,
            Seed = 42,
            TrackPopulations = true
        });
        var expected = new List<(long Evaluations, double Value)>();
        long evaluated = 0;
        var best = double.PositiveInfinity;
        for (var i = 0; i < result.AllPopulations.Count; i++)
        {
            // With no elites, each generation evaluates exactly the candidates in its returned population.
            result.AllPopulations[i].Count.ShouldBe(8);
            evaluated += result.AllPopulations[i].Count;
            var value = result.AllPopulations[i].Min(candidate => candidate.ObjectiveVector[0]);
            if (value < best)
            {
                best = value;
                expected.Add((evaluated, value));
            }
        }
        evaluated.ShouldBe(24);
        result.QualityCurve.Select(point => (point.Evaluations, point.Value[0])).ShouldBe(expected);
        result.QualityCurve[0].Evaluations.ShouldBe(8);
        // Without elites the last generation can be worse than an earlier one, so the curve ends at the best of them all.
        result.QualityCurve[^1].Value[0].ShouldBe(result.BestMedianWorst.Min(generation => generation.Best.ObjectiveVector[0]));
        result.AllPopulations.Count.ShouldBe(3);
    }
}
