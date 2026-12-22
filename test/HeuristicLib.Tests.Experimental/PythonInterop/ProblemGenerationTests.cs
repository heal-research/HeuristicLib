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

    private static IReadOnlyList<double> EvaluateTwoObjectives(double[] objectives)
    {
        var problem = new ProblemGeneration.PythonProblem(_ => objectives, 1, 0.0, 1.0, [false, true]);
        RealVector candidate = [0.5];

        return problem.Evaluate(candidate, RandomNumberGenerator.Create(0));
    }
}
