using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.PythonInterop;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.PythonInterop;

public class ProblemGenerationTests
{
    // Python functions that miss a return statement reach .NET as null.
    [Fact]
    public void PythonProblem_RejectsAnObjectiveFunctionThatReturnsNull()
    {
        var failure = Should.Throw<InvalidOperationException>(() => EvaluateTwoObjectives(null!));

        failure.Message.ShouldBe("The objective function returned null.");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void PythonProblem_RejectsAWrongNumberOfObjectives(int count)
    {
        var failure = Should.Throw<InvalidOperationException>(() => EvaluateTwoObjectives(new double[count]));

        failure.Message.ShouldBe($"The objective function returned {count} objectives, expected 2.");
    }

    [Fact]
    public void PythonProblem_ReturnsTheObjectivesOfTheFunction()
    {
        EvaluateTwoObjectives([1.0, 2.0]).ShouldBe([1.0, 2.0]);
    }

    // A Python session often rewrites its data file and runs again in the same process.
    [Fact]
    public void CreateSymbolicRegressionProblem_ReadsAFileAgainAfterItChanged()
    {
        WithTemporaryFile(".csv", file =>
        {
            var parameters = new SymRegExperimentParameters { TrainingSplit = 1.0 };
            File.WriteAllText(file, "x,y\n1,1\n2,2\n3,3\n");
            ProblemGeneration.CreateSymbolicRegressionProblem(file, parameters).TrainingData.RowCount.ShouldBe(3);

            File.WriteAllText(file, "u,v,y\n1,5,1\n2,6,2\n3,9,3\n4,1,1\n");
            var problem = ProblemGeneration.CreateSymbolicRegressionProblem(file, parameters);

            problem.TrainingData.RowCount.ShouldBe(4);
            problem.TrainingData.Inputs.Columns.Select(column => column.Name).ShouldBe(["u", "v"]);
        });
    }

    [Fact]
    public void CreateTravellingSalesmanProblem_ReadsAFileAgainAfterItChanged()
    {
        WithTemporaryFile(".tsp", file =>
        {
            File.WriteAllText(file, Tsplib("1 0 0", "2 3 4", "3 6 8"));
            ProblemGeneration.CreateTravellingSalesmanProblem(file).ProblemData.NumberOfCities.ShouldBe(3);

            File.WriteAllText(file, Tsplib("1 0 0", "2 3 4", "3 6 8", "4 9 12"));
            ProblemGeneration.CreateTravellingSalesmanProblem(file).ProblemData.NumberOfCities.ShouldBe(4);
        });
    }

    // Repeated runs over one file share its data instead of holding one distance matrix each.
    [Fact]
    public void CreateTravellingSalesmanProblem_SharesTheDataOfAnUnchangedFile()
    {
        WithTemporaryFile(".tsp", file =>
        {
            File.WriteAllText(file, Tsplib("1 0 0", "2 3 4", "3 6 8"));

            var first = ProblemGeneration.CreateTravellingSalesmanProblem(file);
            var second = ProblemGeneration.CreateTravellingSalesmanProblem(file);

            second.ProblemData.ShouldBeSameAs(first.ProblemData);
        });
    }

    private static string Tsplib(params string[] cities) =>
        $"NAME: test\nTYPE: TSP\nDIMENSION: {cities.Length}\nEDGE_WEIGHT_TYPE: EUC_2D\nNODE_COORD_SECTION\n{string.Join('\n', cities)}\nEOF\n";

    private static void WithTemporaryFile(string extension, Action<string> test)
    {
        var file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName() + extension);
        try
        {
            test(file);
        }
        finally
        {
            File.Delete(file);
        }
    }

    private static IReadOnlyList<double> EvaluateTwoObjectives(double[] objectives)
    {
        var problem = new ProblemGeneration.PythonProblem(_ => objectives, 1, 0.0, 1.0, [false, true]);
        RealVector candidate = [0.5];

        return problem.Evaluate(candidate, RandomNumberGenerator.Create(0));
    }
}
