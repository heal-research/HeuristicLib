using HEAL.HeuristicLib.BoolVectors;

namespace HEAL.HeuristicLib.Tests.BoolVectors;

public class BitFlipMoveTests
{
    // Lengths: 0 has no move, 1 is the boundary, 3 has one move per element.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void AFlipOfEachElement_IsListedAndDrawn(int length)
    {
        var candidate = new BoolVector(new bool[length]);
        BitFlipMove[] expected = [.. Enumerable.Range(0, length).Select(position => new BitFlipMove(position))];

        var mutator = new BitFlipMutator { Positions = 1 };
        var space = new BoolVectorSearchSpace(length);

        new BitFlipNeighborhood().ListMoves(candidate, space).ShouldBe(expected);
        var random = RandomNumberGenerator.Create(42);
        Enumerable.Range(0, 50).Count(_ => mutator.TryDrawMove(candidate, random, space, out var _)).ShouldBe(length == 0 ? 0 : 50);
        Enumerable.Range(0, 50)
            .SelectMany(_ => mutator.TryDrawMove(candidate, random, space, out var move) ? [move] : Array.Empty<BitFlipMove>())
            .Distinct().ShouldBe(expected, ignoreOrder: true);
        expected.Select(move => move.Apply(candidate)).ShouldAllBe(neighbor => neighbor.Count(static element => element) == 1);
    }

    // A flip leaves a search space that fixes the number of set elements, whichever way the flips reach the search.
    [Fact]
    public void AFlip_IsRejectedForAFixedCardinality()
    {
        var space = new FixedCardinalityBoolVectorSearchSpace(4, 2);
        var problem = FuncProblem.Create(static (BoolVector _) => 0.0, space, SingleObjective.Minimize);
        var overAll = HillClimber.For(space, new BitFlipNeighborhood(), new RandomBoolVectorCreator());
        var overSome = HillClimber.For(space, new RandomBoolVectorCreator(), new BitFlipMutator { Positions = 1 });

        overAll.Validate(problem).Diagnostics.Select(static diagnostic => diagnostic.Path).ShouldContain("Neighborhood");
        overSome.Validate(problem).Diagnostics.Select(static diagnostic => diagnostic.Path).ShouldContain("Neighborhood.Mutator");
    }

    // At the cardinality 2 of 4 elements there are four pairs. One set element too few or too many leaves only the change
    // that corrects it.
    [Theory]
    [InlineData(new[] { true, true, false, false }, 4)]
    [InlineData(new[] { true, false, false, false }, 3)]
    [InlineData(new[] { true, true, true, false }, 3)]
    public void BitSwaps_AreListedAndDrawnAlike(bool[] elements, int expected)
    {
        var candidate = new BoolVector(elements);
        var space = new FixedCardinalityBoolVectorSearchSpace(4, 2);
        var mutator = new BitSwapMutator();
        var random = RandomNumberGenerator.Create(42);

        var listed = new BitSwapNeighborhood().ListMoves(candidate, space).Select(move => move.Apply(candidate)).ToArray();

        listed.Distinct().Count().ShouldBe(expected);
        listed.Length.ShouldBe(expected);
        listed.ShouldAllBe(neighbor => neighbor.Count(static element => element) == 2);
        Enumerable.Range(0, 100)
            .Select(_ => mutator.MutateCandidate(candidate, random, space))
            .Distinct()
            .ShouldBe(listed, ignoreOrder: true);
    }
}
