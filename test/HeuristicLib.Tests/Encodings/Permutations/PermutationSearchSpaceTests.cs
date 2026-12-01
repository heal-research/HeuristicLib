using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.Permutations;

namespace HEAL.HeuristicLib.Tests.SearchSpaces.Vectors;

public class PermutationSearchSpaceTests
{
    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(0, 1, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, 1, true)]
    [InlineData(4, 3, false)]
    [InlineData(4, 4, true)]
    [InlineData(4, 5, false)]
    public void Contains_AcceptsExactlyTheConfiguredLength(int length, int candidateLength, bool expected)
    {
        var space = new PermutationSearchSpace(length);
        var candidate = Permutation.Create(Enumerable.Range(0, candidateLength).Reverse().ToArray());

        space.Contains(candidate).ShouldBe(expected);
    }

    [Theory]
    [InlineData(0, -1)]
    [InlineData(1, 0)]
    [InlineData(5, 4)]
    public void ConversionToIntegerVectorSearchSpace_PreservesLengthAndPermutationRange(int length, int maximum)
    {
        IntegerVectorSearchSpace converted = new PermutationSearchSpace(length);

        converted.Length.ShouldBe(length);
        converted.Minimum.ShouldBe(new IntegerVector(0));
        converted.Maximum.ShouldBe(new IntegerVector(maximum));
    }
}
