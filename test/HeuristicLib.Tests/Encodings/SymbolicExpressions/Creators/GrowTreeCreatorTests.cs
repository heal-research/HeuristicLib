using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Creators.SymbolicExpressionCreators;

public sealed class GrowTreeCreatorTests
{
    // Scripted draws choose unary operations and enough nodes to reach any permitted depth.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(4, 4)]
    [InlineData(null, 4)]
    public void CreateCandidate_StopsGrowthAtTheEffectiveMaximumDepth(int? maximumDepth, int expectedDepth)
    {
        var space = new ExpressionTreeSearchSpace(10, 4, [Symbols.Negation], ["x0"], constants: []);
        var random = new SequenceRandomNumberGenerator(0.0, 0.99, 0.0, 0.99, 0.0, 0.99, 0.0);
        var creator = new GrowTreeCreator { MaximumDepth = maximumDepth };

        var expression = creator.CreateCandidate(random, space);

        expression.Depth.ShouldBe(expectedDepth);
        expression.Length.ShouldBe(expectedDepth);
        space.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Create_UsesSampledSymbolsAndRespectsStructuralBudgets()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 5,
            maximumDepth: 3,
            operations: [Symbols.Addition],
            variables: ["x0"],
            constants: []);
        var random = new SequenceRandomNumberGenerator(
            0.0,  // Addition at the root.
            0.99, // Allocate three nodes to the first child.
            0.0,  // Addition for the first child.
            0.0,  // First terminal.
            0.0,  // Second terminal.
            0.0); // Root's second terminal.

        var expression = GrowTreeCreation.Create(random, searchSpace);

        expression.ToInfixString().ShouldBe("((x0 + x0) + x0)");
        expression.Length.ShouldBe(5);
        expression.Depth.ShouldBe(3);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void CreateSubtree_LaterSiblingCanUseNodesTheFirstChildDidNotNeed()
    {
        var space = new ExpressionTreeSearchSpace(7, 3, [Symbols.Addition], ["x0"], constants: []);
        const double nextDraw = 0.625;
        var random = new SequenceRandomNumberGenerator(
            0.0,        // Select Addition at the root.
            0.99, 0.99, // Allow five nodes for the first child, which selects a terminal.
            0.99, 0.0,  // Allow five nodes for the second child, which selects Addition.
            0.0, 0.0,   // Choose a one-node budget for each of its leaves.
            nextDraw);

        var root = GrowTreeCreation.CreateSubtree(random, space, maximumLength: 7, maximumDepth: 3);

        root.Arity.ShouldBe(2);
        root.GetChild(0).Length.ShouldBe(1);
        root.GetChild(1).Length.ShouldBe(3);
        random.NextDouble().ShouldBe(nextDraw);
    }

    // A binary operation requires room for itself and both leaves.
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    [InlineData(3, 3)]
    public void CreateSubtree_UsesOnlySymbolsThatFitTheLengthBudget(int lengthBudget, int expectedLength)
    {
        var space = new ExpressionTreeSearchSpace(7, 3, [Symbols.Addition], ["x0"], constants: []);
        var random = new SequenceRandomNumberGenerator(0.0, 0.0, 0.0);

        var root = GrowTreeCreation.CreateSubtree(random, space, lengthBudget, maximumDepth: 3);

        root.Length.ShouldBe(expectedLength);
    }

    // Rejected class: zero and below. One is the smallest valid depth.
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Create_RejectsNonPositiveMaximumDepth(int maximumDepth)
    {
        var searchSpace = new ExpressionTreeSearchSpace(15, 4, [Symbols.Addition], ["x0"], constants: []);

        Should.Throw<ArgumentOutOfRangeException>(() =>
            new GrowTreeCreator { MaximumDepth = maximumDepth }.CreateCandidate(RandomNumberGenerator.Create(123), searchSpace));
    }

    [Fact]
    public void CreatorExecution_RejectsMaximumDepthBeyondTheSearchSpaceLimit()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 4,
            maximumDepth: 2,
            operations: [Symbols.Negation],
            variables: ["x0"],
            constants: []);

        Should.Throw<ArgumentOutOfRangeException>(() =>
            new GrowTreeCreator { MaximumDepth = 4 }.CreateCandidate(RandomNumberGenerator.Create(123), searchSpace));
    }

    // Each budget is invalid below one and above the search space limit: -1, 0 and one past the limit.
    [Theory]
    [InlineData(-1, 4, "maximumLength")]
    [InlineData(0, 4, "maximumLength")]
    [InlineData(16, 4, "maximumLength")]
    [InlineData(15, -1, "maximumDepth")]
    [InlineData(15, 0, "maximumDepth")]
    [InlineData(15, 5, "maximumDepth")]
    public void CreateSubtree_IdentifiesTheInvalidBudget(int maximumLength, int maximumDepth, string expectedParameter)
    {
        var searchSpace = new ExpressionTreeSearchSpace(15, 4, [Symbols.Addition], ["x0"]);

        var error = Should.Throw<ArgumentOutOfRangeException>(() =>
            GrowTreeCreation.CreateSubtree(
                new SequenceRandomNumberGenerator(),
                searchSpace,
                maximumLength,
                maximumDepth));

        error.ParamName.ShouldBe(expectedParameter);
    }
}
