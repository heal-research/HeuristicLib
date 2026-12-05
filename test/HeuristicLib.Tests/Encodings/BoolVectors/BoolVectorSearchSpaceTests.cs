using HEAL.HeuristicLib.Encodings.BoolVectors;

namespace HEAL.HeuristicLib.Tests.SearchSpaces.Vectors;

public class BoolVectorSearchSpaceTests
{
    [Theory]
    [InlineData(0, new bool[] { }, true)]
    [InlineData(0, new[] { true }, false)]
    [InlineData(3, new[] { true, false }, false)]
    [InlineData(3, new[] { false, false, false }, true)]
    [InlineData(3, new[] { true, false, true }, true)]
    [InlineData(3, new[] { true, true, true }, true)]
    [InlineData(3, new[] { true, false, true, false }, false)]
    public void MembershipAndInvariants_RequireOnlyTheConfiguredLength(int length, bool[] values, bool expected)
    {
        var space = new BoolVectorSearchSpace(length);
        var candidate = BoolVector.Create(values);

        space.Contains(candidate).ShouldBe(expected);
        space.Invariants.All(invariant => invariant.Holds(candidate)).ShouldBe(expected);
    }
}
