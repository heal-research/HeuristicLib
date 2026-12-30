using HEAL.HeuristicLib.Permutations;

namespace HEAL.HeuristicLib.Tests.Permutations;

public class PermutationMoveTests
{
    private static readonly Permutation Candidate = [3, 0, 4, 1, 2];

    [Fact]
    public void Apply_ChangesACopyAsTheMoveDescribes()
    {
        new SwapMove(0, 3).Apply(Candidate).ShouldBe([1, 0, 4, 3, 2]);
        new Swap3Move(0, 1, 3).Apply(Candidate).ShouldBe([0, 1, 4, 3, 2]);
        new InversionMove(1, 3).Apply(Candidate).ShouldBe([3, 1, 4, 0, 2]);
        new TranslocationMove(0, 1, 3).Apply(Candidate).ShouldBe([4, 1, 2, 3, 0]);
        new TranslocationMove(0, 1, 3, Inverted: true).Apply(Candidate).ShouldBe([4, 1, 2, 0, 3]);
        Candidate.ShouldBe([3, 0, 4, 1, 2]);
    }

    // Lengths: 0 and 1 have no move, 2 has one, 5 has n(n-1)/2 swaps and inversions and (n-1)^2 insertions.
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(2, 1, 1)]
    [InlineData(5, 10, 16)]
    public void Neighborhoods_ListEveryNeighborOnce(int length, int pairs, int insertions)
    {
        var candidate = Permutation.Range(length);

        ShouldListDistinctNeighbors(new SwapNeighborhood(), pairs);
        ShouldListDistinctNeighbors(new InversionNeighborhood(), pairs);
        ShouldListDistinctNeighbors(new InsertionNeighborhood(), insertions);

        void ShouldListDistinctNeighbors<TMove>(MoveNeighborhood<Permutation, TMove> neighborhood, int expected)
            where TMove : IMove<Permutation>
        {
            var neighbors = neighborhood.ListMoves(candidate).Select(move => move.Apply(candidate)).ToArray();
            neighbors.Length.ShouldBe(expected);
            neighbors.Append(candidate).Distinct().Count().ShouldBe(expected + 1);
        }
    }

    [Fact]
    public void Mutators_DrawEveryListedMove()
    {
        var candidate = Permutation.Range(4);
        ShouldDrawAll(new SwapMutator(), new SwapNeighborhood());
        ShouldDrawAll(new InversionMutator(), new InversionNeighborhood());
        ShouldDrawAll(new InsertionMutator(), new InsertionNeighborhood());

        void ShouldDrawAll<TMove>(MoveMutator<Permutation, TMove> mutator, MoveNeighborhood<Permutation, TMove> neighborhood)
            where TMove : IMove<Permutation>
        {
            var drawn = mutator.Mutate(Enumerable.Repeat(candidate, 500).ToArray(), RandomNumberGenerator.Create(42)).ToHashSet();
            neighborhood.ListMoves(candidate).ShouldAllBe(move => drawn.Contains(move.Apply(candidate)));
        }
    }
}
