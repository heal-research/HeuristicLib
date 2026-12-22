using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Tests.Experimental.Encodings.IntegerVectors;

public sealed class IntegerVectorConstructionNeighborhoodTests
{
    // The search space includes both bounds.
    [Theory]
    [InlineData(3, 3, int.MaxValue, new[] { 3 })]
    [InlineData(3, 4, int.MaxValue, new[] { 3, 4 })]
    [InlineData(-1, 2, int.MaxValue, new[] { -1, 0, 1, 2 })]
    [InlineData(-1, 2, 4, new[] { -1, 0, 1, 2 })]
    [InlineData(-1, 2, 3, new[] { -1, 0, 1 })]
    [InlineData(int.MinValue, int.MaxValue, 3, new[] { int.MinValue, int.MinValue + 1, int.MinValue + 2 })]
    public void Enumerate_ReturnsEveryValueUpToTheMaximumSize(int minimum, int maximum, int maximumSize, int[] expected)
    {
        Moves(MoveMode.Enumerate, minimum, maximum, maximumSize, limit: 10).ShouldBe(expected);
    }

    // maximumSize: below and above the four values, and so far above that the values are shuffled.
    [Theory]
    [InlineData(3, 3)]
    [InlineData(5, 4)]
    [InlineData(100, 4)]
    [InlineData(int.MaxValue, 4)]
    public void RandomWithoutRepetition_ReturnsDistinctValuesAndEnds(int maximumSize, int expectedCount)
    {
        var moves = Moves(MoveMode.RandomWithoutRepetition, -1, 2, maximumSize, limit: 10);

        moves.Count.ShouldBe(expectedCount);
        moves.Distinct().Count().ShouldBe(expectedCount);
        moves.ShouldAllBe(move => move >= -1 && move <= 2);
    }

    // The range has more values than an int can count. Shuffling the first three would never draw from the rest of it.
    [Fact]
    public void RandomWithoutRepetition_DrawsFromTheFullIntegerRange()
    {
        var moves = Moves(MoveMode.RandomWithoutRepetition, int.MinValue, int.MaxValue, maximumSize: 3, limit: 10);

        moves.Count.ShouldBe(3);
        moves.Distinct().Count().ShouldBe(3);
        moves.ShouldContain(move => move > int.MinValue + 2);
    }

    private static List<int> Moves(MoveMode mode, int minimum, int maximum, int maximumSize, int limit)
    {
        var searchSpace = new IntegerVectorSearchSpace(1, minimum, maximum);
        var problem = FuncProblem.Create((IntegerVector _) => 0.0, searchSpace, SingleObjective.Minimize);
        var neighborhood = new IntegerVectorConstructionNeighborhood(mode, maximumSize);

        // Bounded, because a neighborhood that repeats or never ends is what these tests guard against.
        var moves = Task.Run(() => neighborhood.Moves(new IntegerVector(), RandomNumberGenerator.Create(1), searchSpace, problem).Take(limit).ToList());
        moves.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ShouldBeTrue("The moves did not end.");
        return moves.Result;
    }
}
