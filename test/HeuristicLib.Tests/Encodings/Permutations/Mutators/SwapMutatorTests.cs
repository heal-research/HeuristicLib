using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators.PermutationMutators;

public class SwapMutatorTests
{
    [Fact]
    public void Mutate_MatchesReferenceExample()
    {
        var parent = Permutation.Create(0, 1, 2, 3, 4, 5, 6, 7, 8);

        var result = new SwapMutator().MutateCandidate(parent, new SequenceRandomNumberGenerator(0.12, 0.45));

        result.ShouldBe(Permutation.Create(0, 4, 2, 3, 1, 5, 6, 7, 8));
    }

    // Each cell of the draw grid selects one ordered pair of distinct positions, so every unordered pair appears
    // exactly twice when the pair is uniform, and no cell leaves the parent unchanged.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    public void Mutate_SwapsEveryPairOfDistinctPositionsEquallyOften(int length)
    {
        var parent = Permutation.Range(length);
        var counts = new Dictionary<Permutation, int>();
        for (var first = 0; first < length; first++)
        {
            for (var second = 0; second < length - 1; second++)
            {
                var random = new SequenceRandomNumberGenerator((first + 0.5) / length, (second + 0.5) / (length - 1));
                var result = new SwapMutator().MutateCandidate(parent, random);
                counts[result] = counts.GetValueOrDefault(result) + 1;
            }
        }

        counts.Count.ShouldBe(length * (length - 1) / 2);
        counts.Values.ShouldAllBe(count => count == 2);
        counts.ShouldNotContainKey(parent);
    }
}
