using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.RealVectors.Crossovers;

// CrossoverParameterSemanticsTests owns the settings. These cases pin how the variables of one vector are treated: which
// draws each takes, in the order decision, spread and swap after one exchange draw per call, and which bounds it uses.
public class BoundedSimulatedBinaryCrossoverTests
{
    // Eta = 0 and the spread draw 0.5 give the spread factor 0.5 * (2 - 1 / (1 + 2 * d / 6)) for parents 2 and 8 with the
    // distance d to the bound, so the factors are 0.7 on both sides for [0, 10] and 0.75 and 5 / 6 for [-1, 14].
    [Fact]
    public void Cross_LimitsTheSpreadOfEachVariableByItsOwnBounds()
    {
        var random = new SequenceRandomNumberGenerator(0.0, 0.0, 0.5, 0.0, 0.0, 0.5, 0.0);
        var searchSpace = new BoundedRealVectorSearchSpace(2, [0, -1], [10, 14]);

        var (lower, upper) = BoundedSimulatedBinaryCrossover.Cross([2, 2], [8, 8], random, searchSpace, eta: 0, variableProbability: 1, exchangeProbability: 1, swapProbability: 0);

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
        var searchSpace = new BoundedRealVectorSearchSpace(3, [1, 0, 5], [1, 10, 5]);

        var (child1, child2) = CrossWithoutSpread([1, 2, 5], [1, 8, 5], new SequenceRandomNumberGenerator(0.0, 0.0, 0.5, 0.0), searchSpace);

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
        var searchSpace = new BoundedRealVectorSearchSpace(2, -10, 10);

        var (child1, child2) = CrossWithoutSpread([0, 2], [distance, 8], new SequenceRandomNumberGenerator(0.0, 0.0, 0.0, 0.9, 0.0), searchSpace, swapProbability: 0.5);

        child1.ShouldBe(new RealVector(0, 8));
        child2.ShouldBe(new RealVector(distance, 2));
    }

    [Fact]
    public void Cross_CrossesParentsJustBeyondTheClosenessThreshold()
    {
        var distance = Math.BitIncrement(1e-14);
        var searchSpace = new BoundedRealVectorSearchSpace(1, -10, 10);

        var (child1, child2) = CrossWithoutSpread([0], [distance], new SequenceRandomNumberGenerator(0.0, 0.0, 0.5, 0.0), searchSpace);

        child1.ShouldBe(new RealVector(distance));
        child2.ShouldBe(new RealVector(0));
    }

    // The search space holds one bound for each of its two variables. The generator holds no draw, so a draw before the
    // check fails with another exception.
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Cross_RejectsParentsOfAnotherLengthThanTheBoundsBeforeRandomness(int length)
    {
        var searchSpace = new BoundedRealVectorSearchSpace(2, [0, 0], [10, 10]);
        var parent1 = RealVector.Create(Enumerable.Repeat(2.0, length));
        var parent2 = RealVector.Create(Enumerable.Repeat(8.0, length));

        Should.Throw<ArgumentException>(() => CrossWithoutSpread(parent1, parent2, new SequenceRandomNumberGenerator(), searchSpace));
    }

    // A search space cannot hold these bounds, so only the overload that takes them directly has to reject them.
    [Theory]
    [InlineData(double.NaN, 10)]
    [InlineData(0, double.NaN)]
    [InlineData(10, 0)]
    public void Cross_RejectsInvalidBoundsBeforeRandomness(double minimum, double maximum)
    {
        Should.Throw<ArgumentException>(() => BoundedSimulatedBinaryCrossover.Cross([2], [8], new SequenceRandomNumberGenerator(),
            minimum: [minimum], maximum: [maximum], eta: 0, variableProbability: 1, exchangeProbability: 1, swapProbability: 0));
    }

    [Fact]
    public void CrossParents_ReturnsTheFirstChildOfItsSettings()
    {
        var searchSpace = new BoundedRealVectorSearchSpace(50, 0, 10);
        var parents = Parents.From(RealVector.Create(Enumerable.Repeat(2.0, 50)), RealVector.Create(Enumerable.Repeat(8.0, 50)));
        var crossover = new BoundedSimulatedBinaryCrossover { Eta = 3, VariableProbability = 0.9, ExchangeProbability = 0.6, SwapProbability = 0.3 };

        // The exchange is drawn once per call, so several seeds cover a call with it and a call without it.
        foreach (var seed in Enumerable.Range(0, 10))
        {
            var twoChildRng = RandomNumberGenerator.Create(seed);
            var (child1, _) = BoundedSimulatedBinaryCrossover.Cross(parents.Parent1, parents.Parent2, twoChildRng, searchSpace,
                eta: 3, variableProbability: 0.9, exchangeProbability: 0.6, swapProbability: 0.3);

            var oneChildRng = RandomNumberGenerator.Create(seed);
            crossover.CrossParents(parents, oneChildRng, searchSpace).ShouldBe(child1);
            oneChildRng.NextUInt64().ShouldBe(twoChildRng.NextUInt64());
        }
    }

    [Fact]
    public void CrossParents_MatchesFirstChildAndRngStateForEqualFixedAndInfiniteBounds()
    {
        var searchSpace = new BoundedRealVectorSearchSpace(
            4,
            [5.0, -10.0, double.NegativeInfinity, 0.0],
            [5.0, 10.0, double.PositiveInfinity, 10.0]);
        var parents = Parents.From(
            new RealVector(5.0, 3.0, -2.0, 2.0),
            new RealVector(5.0, 3.0, 4.0, 8.0));
        var crossover = new BoundedSimulatedBinaryCrossover
        {
            Eta = 2,
            VariableProbability = 1.0,
            ExchangeProbability = 1.0,
            SwapProbability = 0.5
        };

        foreach (var seed in Enumerable.Range(0, 10))
        {
            var twoChildRng = RandomNumberGenerator.Create(seed);
            var (child1, _) = BoundedSimulatedBinaryCrossover.Cross(
                parents.Parent1, parents.Parent2, twoChildRng, searchSpace,
                eta: 2, variableProbability: 1.0, exchangeProbability: 1.0, swapProbability: 0.5);

            var oneChildRng = RandomNumberGenerator.Create(seed);
            crossover.CrossParents(parents, oneChildRng, searchSpace).ShouldBe(child1);
            oneChildRng.NextUInt64().ShouldBe(twoChildRng.NextUInt64());
        }
    }

    // The infinite distribution index keeps the parent values, so only the swaps show.
    private static (RealVector Child1, RealVector Child2) CrossWithoutSpread(RealVector parent1, RealVector parent2, IRandomNumberGenerator random,
        BoundedRealVectorSearchSpace searchSpace, double swapProbability = 1)
    {
        return BoundedSimulatedBinaryCrossover.Cross(parent1, parent2, random, searchSpace, double.PositiveInfinity, variableProbability: 1, exchangeProbability: 1, swapProbability);
    }
}
