using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Permutations;

public class RandomKeysTests
{
    [Fact]
    public void Decode_ReturnsThePositionsInTheOrderOfTheirKeys()
    {
        Permutation expected = [1, 0, 3, 2];

        RandomKeys.Instance.Decode([0.3, 0.1, 0.9, 0.5], new PermutationSearchSpace(4)).ShouldBe(expected);
    }

    [Fact]
    public void Decode_KeepsTheOrderOfPositionsWithEqualKeys()
    {
        Permutation expected = [1, 3, 0, 2, 4];

        RandomKeys.Instance.Decode([0.5, 0.0, 0.5, 0.0, 0.5], new PermutationSearchSpace(5)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void SearchSpace_HasOneKeyInTheUnitIntervalPerElement(int length)
    {
        RandomKeys.Instance.DeriveSearchSpace(new PermutationSearchSpace(length)).ShouldBe(new BoundedRealVectorSearchSpace(length, 0, 1));
    }
}
