using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Creators;

public sealed class RampedHalfAndHalfTreeCreatorTests
{
    // A full tree starts each pair, including an unpaired final candidate. A null maximum uses the feasible depth.
    [Theory]
    [InlineData(15, 4, null, null, 6, new[] { 2, 3, 4 })]
    [InlineData(15, 4, null, null, 12, new[] { 2, 3, 4, 2, 3, 4 })]
    [InlineData(31, 5, 3, 4, 4, new[] { 3, 4 })]
    [InlineData(15, 6, null, null, 5, new[] { 2, 3, 4 })]
    [InlineData(15, 4, 1, 1, 3, new[] { 1, 1 })]
    [InlineData(15, 4, null, null, 0, new int[] { })]
    public void Create_PairsFullAndGrowAtEachDepthInTheRamp(
        int lengthLimit, int depthLimit, int? minimumDepth, int? maximumDepth, int count, int[] pairDepths)
    {
        var space = new ExpressionTreeSearchSpace(lengthLimit, depthLimit, [Symbols.Addition], ["x0"], constants: []);
        var creator = new RampedHalfAndHalfTreeCreator { MaximumDepth = maximumDepth };
        if (minimumDepth is int minimum)
            creator = creator with { MinimumDepth = minimum };

        var expressions = creator.Create(count, RandomNumberGenerator.Create(123), space);

        expressions.Count.ShouldBe(count);
        var pairs = expressions.Chunk(2).ToArray();
        pairs.Select(pair => pair[0].Depth).ShouldBe(pairDepths);
        pairs.Select(pair => pair[0].Length).ShouldBe(pairDepths.Select(depth => (1 << depth) - 1));
        for (var i = 0; i < count / 2; i++)
            pairs[i][1].Depth.ShouldBeLessThanOrEqualTo(pairDepths[i]);
        expressions.ShouldAllBe(expression => space.Contains(expression));
    }

    [Fact]
    public void Create_UsesGrowForTheSecondTreeOfAPair()
    {
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition], ["x0"], constants: []);
        var creator = new RampedHalfAndHalfTreeCreator { MinimumDepth = 2, MaximumDepth = 2 };
        var random = new SequenceRandomNumberGenerator(0.99, 0.99, 0.99, 0.99, 0.99, 0.99);

        var expressions = creator.Create(2, random, space);

        expressions.Select(tree => tree.Length).ShouldBe([3, 1]);
    }

    [Fact]
    public void Create_RejectsANegativeCandidateCount()
    {
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition], ["x0"], constants: []);
        var creator = new RampedHalfAndHalfTreeCreator();

        var error = Should.Throw<ArgumentOutOfRangeException>(() =>
            creator.Create(-1, RandomNumberGenerator.Create(123), space));

        error.ParamName.ShouldBe("count");
    }

    [Fact]
    public void Create_HandlesTerminalOnlySearchSpaces()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 15,
            maximumDepth: 4,
            operations: Array.Empty<OperationSymbol>(),
            variables: ["x0"],
            constants: []);

        var expressions = new RampedHalfAndHalfTreeCreator().Create(
            4,
            RandomNumberGenerator.Create(123),
            searchSpace);

        expressions.Count.ShouldBe(4);
        expressions.All(expression => expression.Length == 1 && expression.Depth == 1).ShouldBeTrue();
        expressions.All(searchSpace.Contains).ShouldBeTrue();
    }
}
