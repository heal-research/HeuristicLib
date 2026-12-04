using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators.PermutationMutators;

public class InversionMutatorTests
{
    [Fact]
    public void Mutate_MatchesReferenceExample()
    {
        var parent = Permutation.Create(0, 1, 2, 3, 4, 5, 6, 7, 8);

        var result = new InversionMutator().MutateCandidate(parent, new SequenceRandomNumberGenerator(1.5 / 8, 2.5 / 7));

        result.ShouldBe(Permutation.Create(0, 4, 3, 2, 1, 5, 6, 7, 8));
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
