using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.PythonInterop;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TravelingSalesman;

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
        using var file = new TemporaryFile(".csv", "x,y\n1,1\n2,2\n3,3\n");
        var parameters = new SymRegExperimentParameters { TrainingSplit = 1.0 };
        ProblemGeneration.CreateSymbolicRegressionProblem(file.Path, parameters).TrainingData.RowCount.ShouldBe(3);

        File.WriteAllText(file.Path, "u,v,y\n1,5,1\n2,6,2\n3,9,3\n4,1,1\n");
        var problem = ProblemGeneration.CreateSymbolicRegressionProblem(file.Path, parameters);

        problem.TrainingData.RowCount.ShouldBe(4);
        problem.TrainingData.Inputs.Columns.Select(column => column.Name).ShouldBe(["u", "v"]);
    }

    // A file counts as changed when its length differs, or its write time does.
    [Theory]
    [InlineData(new[] { "1 0 0", "2 3 4", "3 6 8", "4 9 12" }, 0, 15.0)]
    [InlineData(new[] { "1 0 0", "2 3 4", "3 0 1" }, 1, 1.0)]
    public void CreateTravellingSalesmanProblem_ReadsAFileAgainAfterItChanged(string[] cities, int secondsLater, double firstToLast)
    {
        using var file = new TemporaryFile(".tsp", Tsplib("1 0 0", "2 3 4", "3 6 8"));
        var lastWrite = File.GetLastWriteTimeUtc(file.Path);
        ProblemGeneration.CreateTravellingSalesmanProblem(file.Path).ProblemData.GetDistance(0, 2).ShouldBe(10.0);

        File.WriteAllText(file.Path, Tsplib(cities));
        File.SetLastWriteTimeUtc(file.Path, lastWrite.AddSeconds(secondsLater));
        var data = ProblemGeneration.CreateTravellingSalesmanProblem(file.Path).ProblemData;

        data.NumberOfCities.ShouldBe(cities.Length);
        data.GetDistance(0, cities.Length - 1).ShouldBe(firstToLast);
    }

    [Fact]
    public void CreateTravellingSalesmanProblem_FollowsASymbolicLinkToAChangedFile()
    {
        using var target = new TemporaryFile(".tsp", Tsplib("1 0 0", "2 3 4", "3 6 8"));
        var link = target.Path + ".link";
        CreateSymbolicLinkOrSkip(() => File.CreateSymbolicLink(link, target.Path));

        try
        {
            ProblemGeneration.CreateTravellingSalesmanProblem(link).ProblemData.NumberOfCities.ShouldBe(3);

            File.WriteAllText(target.Path, Tsplib("1 0 0", "2 3 4", "3 6 8", "4 9 12"));
            ProblemGeneration.CreateTravellingSalesmanProblem(link).ProblemData.NumberOfCities.ShouldBe(4);
        }
        finally
        {
            File.Delete(link);
        }
    }

    // The operating system resolves the link ../data.tsp in the real directory a/b, not next to the linked one.
    [Fact]
    public void CreateTravellingSalesmanProblem_FollowsARelativeLinkInALinkedDirectory()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var directory = root.CreateSubdirectory("a/b").FullName;
            File.WriteAllText(Path.Combine(root.FullName, "a", "data.tsp"), Tsplib("1 0 0", "2 3 4", "3 6 8"));
            var linkedDirectory = Path.Combine(root.FullName, "linked");
            CreateSymbolicLinkOrSkip(() =>
            {
                File.CreateSymbolicLink(Path.Combine(directory, "current.tsp"), Path.Combine("..", "data.tsp"));
                Directory.CreateSymbolicLink(linkedDirectory, directory);
            });

            ProblemGeneration.CreateTravellingSalesmanProblem(Path.Combine(linkedDirectory, "current.tsp")).ProblemData.NumberOfCities.ShouldBe(3);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    private static void CreateSymbolicLinkOrSkip(Action create)
    {
        try
        {
            create();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("The account may not create symbolic links.");
        }
    }

    [Fact]
    public void CreateTravellingSalesmanProblem_SharesTheDataOfAnUnchangedFile()
    {
        using var file = new TemporaryFile(".tsp", Tsplib("1 0 0", "2 3 4", "3 6 8"));

        var first = ProblemGeneration.CreateTravellingSalesmanProblem(file.Path);
        var second = ProblemGeneration.CreateTravellingSalesmanProblem(file.Path);

        second.ProblemData.ShouldBeSameAs(first.ProblemData);
    }

    // Sorting the keys gives the tour 0, 2, 3, 1. The smaller problem reads only its own three cities.
    [Fact]
    public void MultiObjectiveTravellingSalesmanProblem_EvaluatesOneTourForEachDistanceProblem()
    {
        var rectangle = new TravelingSalesmanProblem(new TravelingSalesmanCoordinatesData(new double[,] { { 0, 0 }, { 0, 3 }, { 4, 0 }, { 4, 3 } }));
        var line = new TravelingSalesmanProblem(new TravelingSalesmanCoordinatesData(new double[,] { { 0, 0 }, { 3, 4 }, { 6, 8 } }));
        var problem = new ProblemGeneration.MultiObjectiveTravellingSalesmanProblem([rectangle, line]);
        RealVector keys = [0.0, 0.3, 0.1, 0.2];

        problem.Evaluate(keys, RandomNumberGenerator.NoRandom, TestContext.Current.CancellationToken).ShouldBe([14.0, 20.0]);
    }

    // Two problems that fork the same generator would draw the same noise.
    [Fact]
    public void MultiObjectiveTravellingSalesmanProblem_GivesEachDistanceProblemItsOwnRandomStream()
    {
        var problem = new ProblemGeneration.MultiObjectiveTravellingSalesmanProblem([new NoisyProblem(), new NoisyProblem()]);
        RealVector keys = [0.0, 0.1];

        var noise = problem.Evaluate(keys, RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken);

        noise[0].ShouldNotBe(noise[1]);
        problem.Evaluate(keys, RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken).ShouldBe(noise);
    }

    private sealed class NoisyProblem() : TravelingSalesmanProblem(new TravelingSalesmanCoordinatesData(new double[,] { { 0, 0 }, { 3, 4 } }))
    {
        public override ObjectiveVector Evaluate(Permutation solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default) => random.Fork("Noise").NextDouble();
    }

    private static string Tsplib(params string[] cities) =>
        $"NAME: test\nTYPE: TSP\nDIMENSION: {cities.Length}\nEDGE_WEIGHT_TYPE: EUC_2D\nNODE_COORD_SECTION\n{string.Join('\n', cities)}\nEOF\n";

    private static IReadOnlyList<double> EvaluateTwoObjectives(double[] objectives)
    {
        var problem = new ProblemGeneration.PythonProblem(_ => objectives, 1, 0.0, 1.0, [false, true]);
        RealVector candidate = [0.5];

        return problem.Evaluate(candidate, RandomNumberGenerator.Create(0));
    }
}
