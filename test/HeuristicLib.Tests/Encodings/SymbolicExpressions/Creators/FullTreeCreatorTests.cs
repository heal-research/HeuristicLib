using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators.Creators.SymbolicExpressionCreators;

public sealed class FullTreeCreatorTests
{
    // A null depth uses the length-limited maximum. An explicit depth can request either endpoint.
    [Theory]
    [InlineData(null, 4, 15)]
    [InlineData(1, 1, 1)]
    [InlineData(3, 3, 7)]
    [InlineData(4, 4, 15)]
    public void CreateCandidate_UsesTheExactOrDeepestFeasibleDepth(int? depth, int expectedDepth, int expectedLength)
    {
        var space = new ExpressionTreeSearchSpace(15, 6, [Symbols.Addition], ["x0"], constants: []);
        var creator = new FullTreeCreator { Depth = depth };

        var expression = creator.CreateCandidate(RandomNumberGenerator.Create(123), space);

        expression.Depth.ShouldBe(expectedDepth);
        expression.Length.ShouldBe(expectedLength);
        AssertFullAtDepth(expression.Root, expectedDepth);
        space.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Create_UsesFeasibleAritiesWhenUnaryAndBinaryOperationsAreAvailable()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 5,
            maximumDepth: 4,
            operations: [Symbols.Addition, Symbols.Negation],
            variables: ["x0"],
            constants: []);

        var expression = new FullTreeCreator().CreateCandidate(RandomNumberGenerator.Create(123), searchSpace);

        expression.Length.ShouldBeLessThanOrEqualTo(5);
        expression.Depth.ShouldBe(4);
        AssertFullAtDepth(expression.Root, expression.Depth);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    // The six-node budget fits one binary and one unary child at depth two.
    [Theory]
    [InlineData(new[] { 0.0, 0.99, 0.0 }, 3, 2)]
    [InlineData(new[] { 0.0, 0.0, 0.99, 0.0 }, 2, 3)]
    public void CreateSubtreeAtDepth_SharesTheLengthBudgetBetweenSiblings(
        double[] draws, int firstChildLength, int secondChildLength)
    {
        var space = new ExpressionTreeSearchSpace(6, 3, [Symbols.Addition, Symbols.Negation], ["x0"], constants: []);
        const double nextDraw = 0.625;
        var random = new SequenceRandomNumberGenerator([.. draws, nextDraw]);

        var root = FullTreeCreation.CreateSubtreeAtDepth(random, space, maximumLength: 6, depth: 3);

        root.Arity.ShouldBe(2);
        root.GetChild(0).Length.ShouldBe(firstChildLength);
        root.GetChild(1).Length.ShouldBe(secondChildLength);
        AssertFullAtDepth(root, remainingDepth: 3);
        random.NextDouble().ShouldBe(nextDraw);
    }

    // Rejected class: zero and below. One is the smallest valid depth.
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Create_RejectsNonPositiveDepth(int depth)
    {
        var searchSpace = new ExpressionTreeSearchSpace(15, 4, [Symbols.Addition], ["x0"], constants: []);

        Should.Throw<InvalidOperationException>(() =>
            new FullTreeCreator { Depth = depth }.CreateCandidate(RandomNumberGenerator.Create(123), searchSpace));
    }

    [Fact]
    public void CreatorExecution_RejectsDepthBeyondTheSearchSpaceMaximum()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 3,
            maximumDepth: 2,
            operations: [Symbols.Addition],
            variables: ["x0"],
            constants: []);

        Should.Throw<ArgumentOutOfRangeException>(() =>
            new FullTreeCreator { Depth = 3 }.CreateCandidate(RandomNumberGenerator.Create(123), searchSpace));
    }

    [Fact]
    public void CreatorExecution_RejectsDepthThatCannotFitWithinTheSearchSpaceLength()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 3,
            maximumDepth: 3,
            operations: [Symbols.Addition],
            variables: ["x0"],
            constants: []);

        Should.Throw<ArgumentException>(() =>
            new FullTreeCreator { Depth = 3 }.CreateCandidate(RandomNumberGenerator.Create(123), searchSpace));
    }

    [Fact]
    public void CreateSubtreeAtDepth_RejectsAnInfeasibleLengthBudget()
    {
        var searchSpace = new ExpressionTreeSearchSpace(15, 4, [Symbols.Addition], ["x0"], constants: []);

        var error = Should.Throw<ArgumentException>(() =>
            FullTreeCreation.CreateSubtreeAtDepth(
                new SequenceRandomNumberGenerator(),
                searchSpace,
                maximumLength: 6,
                depth: 3));

        error.ParamName.ShouldBe("maximumLength");
    }

    // Each budget is invalid below one and above the search space limit: -1, 0 and one past the limit.
    [Theory]
    [InlineData(-1, 4, "maximumLength")]
    [InlineData(0, 4, "maximumLength")]
    [InlineData(16, 4, "maximumLength")]
    [InlineData(15, -1, "depth")]
    [InlineData(15, 0, "depth")]
    [InlineData(15, 5, "depth")]
    public void CreateSubtreeAtDepth_IdentifiesTheInvalidBudget(int maximumLength, int depth, string expectedParameter)
    {
        var searchSpace = new ExpressionTreeSearchSpace(15, 4, [Symbols.Addition], ["x0"], constants: []);

        var error = Should.Throw<ArgumentOutOfRangeException>(() =>
            FullTreeCreation.CreateSubtreeAtDepth(
                new SequenceRandomNumberGenerator(),
                searchSpace,
                maximumLength,
                depth));

        error.ParamName.ShouldBe(expectedParameter);
    }

    [Fact]
    public void Create_ReturnsATerminalWhenNoOperationsAreAvailable()
    {
        var searchSpace = new ExpressionTreeSearchSpace(15, 4, Array.Empty<OperationSymbol>(), ["x0"], constants: []);

        var expression = FullTreeCreation.Create(RandomNumberGenerator.Create(123), searchSpace);

        expression.Root.ShouldBeOfType<VariableExpressionNode>();
        expression.Length.ShouldBe(1);
        expression.Depth.ShouldBe(1);
    }

    private static void AssertFullAtDepth(ExpressionNode node, int remainingDepth)
    {
        if (remainingDepth == 1)
        {
            node.ShouldBeAssignableTo<TerminalExpressionNode>();
            return;
        }

        node.ShouldBeAssignableTo<OperationExpressionNode>();
        for (var i = 0; i < node.Arity; i++)
            AssertFullAtDepth(node.GetChild(i), remainingDepth - 1);
    }
}
