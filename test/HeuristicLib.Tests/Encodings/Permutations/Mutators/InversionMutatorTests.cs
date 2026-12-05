using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators.PermutationMutators;

public class InversionMutatorTests
{
    [Fact]
    public void Mutate_MatchesReferenceExample()
    {
        var parent = Permutation.Create(0, 1, 2, 3, 4, 5, 6, 7, 8);

        var result = new InversionMutator().MutateCandidate(parent, new SequenceRandomNumberGenerator(1.5 / 9, 3.5 / 8));

        result.ShouldBe(Permutation.Create(0, 4, 3, 2, 1, 5, 6, 7, 8));
    }

    // Each cell of the draw grid selects one ordered pair of distinct positions, so every unordered pair, and with it
    // every segment, appears exactly twice when the pair is uniform.
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(6)]
    public void Mutate_DrawsEveryPairOfDistinctPositionsEquallyOften(int length)
    {
        var parent = Permutation.Range(length);
        var counts = new Dictionary<Permutation, int>();
        for (var first = 0; first < length; first++)
        {
            for (var second = 0; second < length - 1; second++)
            {
                var random = new SequenceRandomNumberGenerator((first + 0.5) / length, (second + 0.5) / (length - 1));
                var result = new InversionMutator().MutateCandidate(parent, random);
                counts[result] = counts.GetValueOrDefault(result) + 1;
            }
        }

        counts.Count.ShouldBe(length * (length - 1) / 2);
        counts.Values.ShouldAllBe(count => count == 2);
    }

    [Fact]
    public void Mutate_AlwaysReversesAtLeastTwoPositions()
    {
        for (var length = 2; length < 12; length++)
        {
            var parent = Permutation.Range(length);
            for (var seed = 0; seed < 50; seed++)
            {
                var result = new InversionMutator().MutateCandidate(parent, RandomNumberGenerator.Create(seed));

                result.ShouldNotBe(parent, $"length {length}, seed {seed}");
            }
        }
    }
}
