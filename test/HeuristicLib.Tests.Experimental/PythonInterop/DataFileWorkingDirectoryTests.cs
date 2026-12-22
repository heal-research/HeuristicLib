using HEAL.HeuristicLib.PythonInterop;

namespace HEAL.HeuristicLib.Tests.PythonInterop;

// The working directory belongs to the whole process, so no other test may run at the same time.
[CollectionDefinition(nameof(DataFileWorkingDirectoryTests), DisableParallelization = true)]
[Collection(nameof(DataFileWorkingDirectoryTests))]
public class DataFileWorkingDirectoryTests
{
    // Both files have the same relative path, length and write time, so only their full paths tell them apart.
    [Fact]
    public void CreateSymbolicRegressionProblem_ReadsARelativePathInTheCurrentDirectory()
    {
        var parameters = new SymRegExperimentParameters { TrainingSplit = 1.0 };
        var original = Directory.GetCurrentDirectory();
        var root = Directory.CreateTempSubdirectory();
        try
        {
            ReadIn("first", "x,y\n1,1\n2,2\n").ShouldBe("x");
            ReadIn("second", "z,y\n1,1\n2,2\n").ShouldBe("z");
        }
        finally
        {
            Directory.SetCurrentDirectory(original);
            root.Delete(recursive: true);
        }

        string ReadIn(string directory, string content)
        {
            Directory.SetCurrentDirectory(root.CreateSubdirectory(directory).FullName);
            File.WriteAllText("data.csv", content);
            File.SetLastWriteTimeUtc("data.csv", DateTime.UnixEpoch);

            return ProblemGeneration.CreateSymbolicRegressionProblem("data.csv", parameters).TrainingData.Inputs.Columns.ShouldHaveSingleItem().Name;
        }
    }
}
