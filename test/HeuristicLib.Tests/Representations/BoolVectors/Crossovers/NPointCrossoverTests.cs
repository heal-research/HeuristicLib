using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.BoolVectors.Crossovers;

public class NPointCrossoverTests
{
    [Fact]
    public void Cross_MatchesReferenceExamplesAndKeepsParentsUnchanged()
    {
        BoolVector first = [false, false, false, false, true, false, false, false, false];
        BoolVector second = [true, true, false, true, false, false, false, false, true];
        NPointCrossover.Cross(first, second, new SequenceRandomNumberGenerator(3.5 / 8), 1)
            .ShouldBe(new BoolVector(false, false, false, false, false, false, false, false, true));
        NPointCrossover.Cross(first, second, new SequenceRandomNumberGenerator(3.5 / 8, 4.5 / 7), 2)
            .ShouldBe(new BoolVector(false, false, false, false, false, false, false, false, false));
        NPointCrossover.Cross(second, first, new SequenceRandomNumberGenerator(3.5 / 8, 4.5 / 7), 2)
            .ShouldBe(new BoolVector(true, true, false, true, true, false, false, false, true));
        first[4].ShouldBeTrue();
        second[4].ShouldBeFalse();
    }

    // Lengths zero and one have no cuts. Length two has just one, even when more are requested.
    [Theory]
    [InlineData(0, new bool[0])]
    [InlineData(1, new[] { false })]
    [InlineData(2, new[] { false, true })]
    public void Cross_CutsOnlyBetweenElements(int length, bool[] expected)
    {
        var first = new BoolVector(Enumerable.Repeat(false, length));
        var second = new BoolVector(Enumerable.Repeat(true, length));
        var random = length < 2 ? new SequenceRandomNumberGenerator() : new SequenceRandomNumberGenerator(0.0);

        NPointCrossover.Cross(first, second, random, 2).ToArray().ShouldBe(expected);
    }

    // Parents of length three have two positions between elements, so the count is clamped to [0, 2], and each zero
    // draw cuts at the first remaining position. Count classes: at most zero copies the first parent without drawing,
    // one cuts once, and a count at or above two switches at every position after the first.
    [Theory]
    [InlineData(int.MinValue, 0, new[] { false, false, false })]
    [InlineData(-1, 0, new[] { false, false, false })]
    [InlineData(0, 0, new[] { false, false, false })]
    [InlineData(1, 1, new[] { false, true, true })]
    [InlineData(2, 2, new[] { false, true, false })]
    [InlineData(3, 2, new[] { false, true, false })]
    [InlineData(int.MaxValue, 2, new[] { false, true, false })]
    public void Cross_ClampsTheCutCountToThePositionsBetweenElements(int numberOfPoints, int draws, bool[] expected)
    {
        var random = new SequenceRandomNumberGenerator(new double[draws]);

        NPointCrossover.Cross([false, false, false], [true, true, true], random, numberOfPoints).ShouldBe(new BoolVector(expected));
    }

    [Fact]
    public void Configuration_ResolvesANonpositiveCutCountAndCopiesTheFirstParent()
    {
        var problem = FuncProblem.Create((BoolVector candidate) => candidate.TrueCount(), new BoolVectorSearchSpace(2), SingleObjective.Minimize);
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).For<BoolVector, BoolVectorSearchSpace, IProblem<BoolVector, BoolVectorSearchSpace>>(problem)
            .Resolve(new NPointCrossover { NumberOfPoints = 0 });

        executor.Cross([Parents.From(new BoolVector(false, false), new BoolVector(true, true))], new SequenceRandomNumberGenerator())
            .ShouldHaveSingleItem().ShouldBe(new BoolVector(false, false));
    }

    // Repeatedly drawing the first or last available cut must select distinct positions.
    [Theory]
    [InlineData(2, 0.0, new[] { false, true, false, false, false })]
    [InlineData(2, Boundaries.JustBelowOne, new[] { false, false, false, true, false })]
    [InlineData(3, 0.0, new[] { false, true, false, true, true })]
    [InlineData(3, Boundaries.JustBelowOne, new[] { false, false, true, false, true })]
    public void Cross_CutsAtDistinctPositionsEvenWhenDrawsRepeat(int cuts, double draw, bool[] expected)
    {
        BoolVector first = [false, false, false, false, false];
        BoolVector second = [true, true, true, true, true];

        var draws = Enumerable.Repeat(draw, cuts).ToArray();
        NPointCrossover.Cross(first, second, new SequenceRandomNumberGenerator(draws), cuts).ToArray().ShouldBe(expected);
        NPointCrossover.Cross(second, first, new SequenceRandomNumberGenerator(draws), cuts).ToArray().ShouldBe(expected.Select(bit => !bit).ToArray());
    }

    [Fact]
    public void Cross_HandlesManyCutsBeyondStackAllocationBudget()
    {
        const int length = 400;
        const int cuts = 5;
        var first = new BoolVector(Enumerable.Repeat(false, length));
        var second = new BoolVector(Enumerable.Repeat(true, length));

        var child = NPointCrossover.Cross(first, second, RandomNumberGenerator.Create(17), cuts);

        child.Count.ShouldBe(length);
        child[0].ShouldBeFalse();
        var transitions = Enumerable.Range(1, length - 1).Count(i => child[i] != child[i - 1]);
        transitions.ShouldBe(cuts);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Cross_WhenSecondParentIsShorter_Throws(int cuts)
    {
        BoolVector first = [false, false, false, false, false, false];
        BoolVector shorter = [true, true];

        Should.Throw<ArgumentOutOfRangeException>(() =>
            NPointCrossover.Cross(first, shorter, new SequenceRandomNumberGenerator(0.0, 0.5), cuts));
    }
}
