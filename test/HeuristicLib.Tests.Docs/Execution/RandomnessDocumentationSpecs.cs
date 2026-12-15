using System.Globalization;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.Execution;

public sealed class RandomnessDocumentationSpecs
{
    [Fact]
    public void TheSamplingHelpersDrawTheQuotedValues()
    {
        var random = RandomNumberGenerator.Create(seed: 123);
        var searchSpace = new TestFunctionProblem(new RastriginFunction(dimension: 4)).SearchSpace;

        #region randomness-draw-values
        double unitValue = random.NextDouble();
        double boundedValue = random.NextDouble(-5.0, 5.0);
        double normalValue = random.NextNormal(mu: 0.0, sigma: 1.0);
        RealVector candidate = random.NextRealVectorUniform(searchSpace);
        #endregion randomness-draw-values

        // The page quotes these values rounded to four decimals and the candidate to three.
        Math.Round(unitValue, 4).ShouldBe(0.7379);
        Math.Round(boundedValue, 4).ShouldBe(-3.7356);
        Math.Round(normalValue, 4).ShouldBe(0.4263);
        candidate.Select(value => Math.Round(value, 3)).ShouldBe([-0.958, -2.989, -2.64, -2.737]);
    }

    [Fact]
    public void ForkingWithTheSameKeyPrintsTheSameFirstDraw()
    {
        // The page shows the output of an invariant-culture console.
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        #region randomness-fork
        var root = RandomNumberGenerator.Create(seed: 123);

        Console.WriteLine($"root.Fork(0) first draw: {root.Fork(0).NextDouble():F4}");
        Console.WriteLine($"root.Fork(1) first draw: {root.Fork(1).NextDouble():F4}");
        Console.WriteLine($"root.Fork(0) again:      {root.Fork(0).NextDouble():F4}");
        #endregion randomness-fork

        // The page quotes this output.
        PrintedOutput.Lines().ShouldBe([
            "root.Fork(0) first draw: 0.7457",
            "root.Fork(1) first draw: 0.9445",
            "root.Fork(0) again:      0.7457"
        ]);
    }
}
