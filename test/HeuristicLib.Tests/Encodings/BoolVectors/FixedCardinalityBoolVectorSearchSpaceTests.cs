using HEAL.HeuristicLib.Encodings.BoolVectors;

namespace HEAL.HeuristicLib.Tests.SearchSpaces.Vectors;

public class FixedCardinalityBoolVectorSearchSpaceTests
{
    [Theory]
    [InlineData(0, 0, new bool[] { }, true)]
    [InlineData(0, 0, new[] { false }, false)]
    [InlineData(3, 0, new[] { false, false, false }, true)]
    [InlineData(3, 0, new[] { true, false, false }, false)]
    [InlineData(3, 3, new[] { true, true, true }, true)]
    [InlineData(3, 3, new[] { true, false, true }, false)]
    [InlineData(4, 2, new[] { true, false, true, false }, true)]
    [InlineData(4, 2, new[] { false, true, false, true }, true)]
    [InlineData(4, 2, new[] { true, false, false, false }, false)]
    [InlineData(4, 2, new[] { true, true, true, false }, false)]
    [InlineData(4, 2, new[] { true, true, false }, false)]
    [InlineData(4, 2, new[] { true, false, true, false, false }, false)]
    public void MembershipAndInvariants_RequireTheConfiguredLengthAndCardinality(int length, int cardinality, bool[] values, bool expected)
    {
        var space = new FixedCardinalityBoolVectorSearchSpace(length, cardinality);
        var candidate = BoolVector.Create(values);

        space.Contains(candidate).ShouldBe(expected);
        space.Invariants.All(invariant => invariant.Holds(candidate)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(-1, 0, "length")]
    [InlineData(3, -1, "cardinality")]
    [InlineData(3, 4, "cardinality")]
    public void Constructor_IdentifiesTheInvalidLengthOrCardinality(int length, int cardinality, string expectedParameter)
    {
        var error = Should.Throw<ArgumentOutOfRangeException>(
            () => new FixedCardinalityBoolVectorSearchSpace(length, cardinality));

        error.ParamName.ShouldBe(expectedParameter);
    }

    /// <summary>
    /// The membership difference this space introduces is the point of it: the same candidate representation belongs
    /// to the unconstrained space and does not belong here, so the search space type argument carries information the
    /// candidate type cannot.
    /// </summary>
    [Fact]
    public void UnconstrainedSpace_AcceptsCandidatesThisSpaceRejects()
    {
        var constrained = new FixedCardinalityBoolVectorSearchSpace(length: 4, cardinality: 2);
        var unconstrained = constrained.ToUnconstrained();

        var offCardinality = BoolVector.Create(true, true, true, false);

        unconstrained.Length.ShouldBe(constrained.Length);
        unconstrained.Contains(offCardinality).ShouldBeTrue();
        constrained.Contains(offCardinality).ShouldBeFalse();
    }
}
