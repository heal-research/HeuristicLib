using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Experimental.Moves;

/// <summary>The moves that build a vector element by element.</summary>
public sealed class AppendMoveTests
{
    // Partly built vectors of length 0 and 1 have moves, and the full length 2 has none.
    [Fact]
    public void BoolVectorAppendNeighborhood_ListsBothValuesUntilTheVectorIsComplete()
    {
        var neighborhood = new BoolVectorAppendNeighborhood();
        var space = new BoolVectorSearchSpace(2);

        Neighbors([]).ShouldBe([[false], [true]]);
        Neighbors([true]).ShouldBe([[true, false], [true, true]]);
        Neighbors([true, false]).ShouldBeEmpty();

        IEnumerable<BoolVector> Neighbors(BoolVector candidate)
        {
            return neighborhood.ListMoves(candidate, space).Select(move => move.Apply(candidate));
        }
    }

    // The search space includes both bounds. The last row starts at the largest integers, where counting an int overflows.
    [Theory]
    [InlineData(3, 3, new[] { 3 })]
    [InlineData(3, 4, new[] { 3, 4 })]
    [InlineData(-1, 2, new[] { -1, 0, 1, 2 })]
    [InlineData(int.MaxValue - 1, int.MaxValue, new[] { int.MaxValue - 1, int.MaxValue })]
    public void IntegerVectorAppendNeighborhood_ListsEveryValueWithinTheBounds(int minimum, int maximum, int[] expected)
    {
        var space = new IntegerVectorSearchSpace(1, minimum, maximum);
        var neighborhood = new IntegerVectorAppendNeighborhood();

        neighborhood.ListMoves(new IntegerVector(), space).Take(10).Select(static move => move.Value).ShouldBe(expected);
        neighborhood.ListMoves(new IntegerVector(minimum), space).ShouldBeEmpty();
    }

    // The list is lazy, so a range with more values than an int can count can still be started.
    [Fact]
    public void IntegerVectorAppendNeighborhood_StartsTheFullIntegerRange()
    {
        var space = new IntegerVectorSearchSpace(1, int.MinValue, int.MaxValue);

        new IntegerVectorAppendNeighborhood().ListMoves(new IntegerVector(), space).Take(2).Select(static move => move.Value)
            .ShouldBe([int.MinValue, int.MinValue + 1]);
    }

    [Fact]
    public void IntegerVectorAppendMutator_DrawsEveryValueWithinTheBounds()
    {
        var space = new IntegerVectorSearchSpace(2, -1, 2);
        var mutator = new IntegerVectorAppendMutator();

        Draw(new IntegerVector(0)).Select(static move => move.Value).Distinct().ShouldBe([-1, 0, 1, 2], ignoreOrder: true);
        Draw(new IntegerVector(0, 0)).ShouldBeEmpty();

        IntegerVectorAppendMove[] Draw(IntegerVector current)
        {
            var random = RandomNumberGenerator.Create(42);
            return [
                .. Enumerable.Range(0, 100)
                    .SelectMany(_ => mutator.TryDrawMove(current, random, space, out var move)
                        ? [move]
                        : Array.Empty<IntegerVectorAppendMove>())
            ];
        }
    }

    // Every position has its own bounds: 0 to 1 first and 5 to 6 second.
    [Fact]
    public void RealVectorAppendMutator_DrawsWithinTheBoundsOfTheNextPosition()
    {
        var space = new BoundedRealVectorSearchSpace(2, new RealVector(0.0, 5.0), new RealVector(1.0, 6.0));
        var mutator = new RealVectorAppendMutator();

        Draw(new RealVector()).ShouldAllBe(move => move.Value >= 0.0 && move.Value <= 1.0);
        Draw(new RealVector(0.5)).ShouldAllBe(move => move.Value >= 5.0 && move.Value <= 6.0);
        Draw(new RealVector(0.5, 5.5)).ShouldBeEmpty();

        RealVectorAppendMove[] Draw(RealVector current)
        {
            var random = RandomNumberGenerator.Create(42);
            return [
                .. Enumerable.Range(0, 100)
                    .SelectMany(_ => mutator.TryDrawMove(current, random, space, out var move)
                        ? [move]
                        : Array.Empty<RealVectorAppendMove>())
            ];
        }
    }
}
