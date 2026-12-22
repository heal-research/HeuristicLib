using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.RealVectors;

// CrossoverParameterSemanticsTests owns the settings. These cases pin how the variables of one vector are treated: which
// draws each takes, in the order decision, spread and swap after one exchange draw per call, and which bounds it uses.
public class BoundedSimulatedBinaryCrossoverTests
{
    // Eta = 0 and the spread draw 0.5 give the spread factor 0.5 * (2 - 1 / (1 + 2 * d / 6)) for parents 2 and 8 with the
    // distance d to the bound, so the factors are 0.7 on both sides for [0, 10] and 0.75 and 5 / 6 for [-1, 14].
    [Fact]
    public void Cross_LimitsTheSpreadOfEachVariableByItsOwnBounds()
    {
        var crossover = new BoundedSimulatedBinaryCrossover { Eta = 0, ProbVar = 1, ProbExch = 1, ProbBin = 0 };
        var searchSpace = new BoundedRealVectorSearchSpace(2, [0, -1], [10, 14]);

        var (lower, upper) = crossover.Do([2, 2], [8, 8], searchSpace,
            new SequenceRandomNumberGenerator(0.0, 0.0, 0.5, 0.0, 0.0, 0.5, 0.0));

        lower[0].ShouldBe(2.9, 1e-12);
        upper[0].ShouldBe(7.1, 1e-12);
        lower[1].ShouldBe(2.75, 1e-12);
        upper[1].ShouldBe(7.5, 1e-12);
    }

    // The infinite Eta keeps the parent values, so the certain swap shows which variables were crossed. The generator
    // holds the draws of the middle variable only.
    [Fact]
    public void Cross_DrawsNothingForAVariableWithEqualBounds()
    {
        var crossover = CreateSwappingCrossover();
        var searchSpace = new BoundedRealVectorSearchSpace(3, [1, 0, 5], [1, 10, 5]);

        var (child1, child2) = crossover.Do([1, 2, 5], [1, 8, 5], searchSpace, new SequenceRandomNumberGenerator(0.0, 0.0, 0.5, 0.0));

        child1.ShouldBe(new RealVector(1, 8, 5));
        child2.ShouldBe(new RealVector(1, 2, 5));
    }

    // distance: kept for distance <= 1e-14, crossed above, which the next test checks. A kept variable takes its decision
    // draw and no other, so the second variable decides by the third draw and swaps by the last one.
    [Theory]
    [InlineData(0.0)]
    [InlineData(1e-14)]
    public void Cross_KeepsParentsThatAreTooCloseAfterTheirDecisionDraw(double distance)
    {
        var crossover = CreateSwappingCrossover() with { ProbBin = 0.5 };
        var searchSpace = new BoundedRealVectorSearchSpace(2, -10, 10);

        var (child1, child2) = crossover.Do([0, 2], [distance, 8], searchSpace, new SequenceRandomNumberGenerator(0.0, 0.0, 0.0, 0.9, 0.0));

        child1.ShouldBe(new RealVector(0, 8));
        child2.ShouldBe(new RealVector(distance, 2));
    }

    [Fact]
    public void Cross_CrossesParentsJustBeyondTheClosenessThreshold()
    {
        var distance = Math.BitIncrement(1e-14);
        var searchSpace = new BoundedRealVectorSearchSpace(1, -10, 10);

        var (child1, child2) = CreateSwappingCrossover().Do([0], [distance], searchSpace, new SequenceRandomNumberGenerator(0.0, 0.0, 0.5, 0.0));

        child1.ShouldBe(new RealVector(distance));
        child2.ShouldBe(new RealVector(0));
    }

    private static BoundedSimulatedBinaryCrossover CreateSwappingCrossover()
    {
        return new BoundedSimulatedBinaryCrossover { Eta = double.PositiveInfinity, ProbVar = 1, ProbExch = 1, ProbBin = 1 };
    }
}
