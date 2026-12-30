using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Creators;

public sealed class BalancedTreeCreatorTests
{
    // A unary grammar makes every requested length feasible. The default sampler includes both ends.
    [Theory]
    [InlineData(null, 0.0, 1)]
    [InlineData(null, 0.5, 4)]
    [InlineData(null, Boundaries.JustBelowOne, 7)]
    [InlineData(1, Boundaries.JustBelowOne, 1)]
    [InlineData(4, Boundaries.JustBelowOne, 4)]
    [InlineData(7, 0.0, 7)]
    public void CreateCandidate_UsesTheConfiguredLengthOrSamplesTheInclusiveRange(
        int? requestedLength, double firstDraw, int expectedLength)
    {
        var space = new ExpressionTreeSearchSpace(7, 7, [Symbols.Negation], ["x0"], constants: []);
        var creator = new BalancedTreeCreator
        {
            RequestedLengthDistribution = requestedLength is int length ? new FixedDistribution<int>(length) : null
        };
        var random = new SequenceRandomNumberGenerator([firstDraw, .. new double[7]]);

        var expression = creator.CreateCandidate(random, space);

        expression.Length.ShouldBe(expectedLength);
        expression.Depth.ShouldBe(expectedLength);
        space.Contains(expression).ShouldBeTrue();
    }

    // Invalid sampled lengths: negative, zero and one above the maximum length of 7.
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(8)]
    public void CreateCandidate_RejectsAnInvalidSampleBeforeCreatingNodes(int requestedLength)
    {
        var space = new ExpressionTreeSearchSpace(7, 7, [Symbols.Negation], ["x0"], constants: []);
        var creator = new BalancedTreeCreator { RequestedLengthDistribution = new FixedDistribution<int>(requestedLength) };

        var error = Should.Throw<ArgumentOutOfRangeException>(() =>
            creator.CreateCandidate(new SequenceRandomNumberGenerator(), space));

        error.ParamName.ShouldBe("requestedLength");
    }

    [Fact]
    public void Create_ExpandsEveryShallowerPositionBeforeTheNextLevel()
    {
        var searchSpace = CreateBinarySearchSpace(maximumLength: 7, maximumDepth: 4);
        const double nextDraw = 0.625;
        var random = new SequenceRandomNumberGenerator(0.0, 0.0, 0.0, 0.0, 0.0, 0.0, 0.0, nextDraw);

        var expression = BalancedTreeCreator.Create(
            random,
            searchSpace,
            requestedLength: 7);

        expression.Length.ShouldBe(7);
        expression.Depth.ShouldBe(3);
        expression.Root.ShouldBeOfType<BinaryExpressionNode>();
        expression.Root.GetChild(0).ShouldBeOfType<BinaryExpressionNode>();
        expression.Root.GetChild(1).ShouldBeOfType<BinaryExpressionNode>();
        searchSpace.Contains(expression).ShouldBeTrue();
        random.NextDouble().ShouldBe(nextDraw);
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(4, 0)]
    public void Create_AllowsAnEarlyTerminalOnlyWhenAnotherPositionCanExpand(int maximumDepth, int expectedRightArity)
    {
        var space = CreateBinarySearchSpace(maximumLength: 7, maximumDepth);
        var random = new SequenceRandomNumberGenerator(
            0.0,        // Select the root position.
            0.0, 0.99,  // Select and expand the left child.
            0.0,        // Select the last shallow position.
            0.0, 0.99,  // When deeper growth is possible, allow and select a terminal.
            0.0, 0.0, 0.0, 0.0, 0.0, 0.0);

        var expression = BalancedTreeCreator.Create(random, space, requestedLength: 7, irregularity: 0.5);

        expression.Length.ShouldBe(7);
        expression.Root.GetChild(0).Arity.ShouldBe(2);
        expression.Root.GetChild(1).Arity.ShouldBe(expectedRightArity);
        space.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Create_DistributesAnIncompleteLevelAcrossShallowPositions()
    {
        var searchSpace = CreateBinarySearchSpace(maximumLength: 5, maximumDepth: 4);

        var expression = BalancedTreeCreator.Create(
            RandomNumberGenerator.Create(123),
            searchSpace,
            requestedLength: 5);

        var root = expression.Root.ShouldBeOfType<BinaryExpressionNode>();
        var operationChildren = new[] { root.Left, root.Right }
            .Count(child => child is BinaryExpressionNode);

        expression.Length.ShouldBe(5);
        expression.Depth.ShouldBe(3);
        operationChildren.ShouldBe(1);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Create_DoesNotExceedTheSearchSpaceWhenArityCannotReachTheRequestedLength()
    {
        var searchSpace = CreateBinarySearchSpace(maximumLength: 4, maximumDepth: 3);

        var expression = BalancedTreeCreator.Create(
            RandomNumberGenerator.Create(123),
            searchSpace,
            requestedLength: 4);

        expression.Length.ShouldBe(3);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Create_StopsExpandingAtTheMaximumDepth()
    {
        var searchSpace = CreateBinarySearchSpace(maximumLength: 15, maximumDepth: 2);

        var expression = BalancedTreeCreator.Create(
            RandomNumberGenerator.Create(123),
            searchSpace,
            requestedLength: 15);

        expression.Length.ShouldBe(3);
        expression.Depth.ShouldBe(2);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Create_ReturnsATerminalWhenNoOperationsAreAvailable()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 15,
            maximumDepth: 4,
            operations: [],
            variables: ["x0"],
            constants: []);

        var expression = BalancedTreeCreator.Create(
            RandomNumberGenerator.Create(123),
            searchSpace,
            requestedLength: 15);

        expression.Root.ShouldBeOfType<VariableExpressionNode>();
        expression.Length.ShouldBe(1);
    }

    [Fact]
    public void Create_UsesUnaryOperationsToReachEvenRequestedLengths()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 4,
            maximumDepth: 4,
            operations: [Symbols.Negation],
            variables: ["x0"],
            constants: []);

        var expression = BalancedTreeCreator.Create(
            RandomNumberGenerator.Create(123),
            searchSpace,
            requestedLength: 4);

        expression.Length.ShouldBe(4);
        expression.Depth.ShouldBe(4);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    // Irregularity is a threshold rate: never for NaN or values at most zero, a draw strictly below it in (0, 1), always from one.
    [Theory]
    [InlineData(double.NaN, 0.0, 3)]
    [InlineData(double.NegativeInfinity, 0.0, 3)]
    [InlineData(Boundaries.JustBelowZero, 0.0, 3)]
    [InlineData(0.0, 0.0, 3)]
    [InlineData(Boundaries.JustAboveZero, 0.0, 4)]
    [InlineData(0.5, 0.5, 3)]
    [InlineData(0.5, 0.49999999999999994, 4)]
    [InlineData(Boundaries.JustBelowOne, Boundaries.JustBelowOne, 3)]
    [InlineData(1.0, Boundaries.JustBelowOne, 4)]
    [InlineData(Boundaries.JustAboveOne, Boundaries.JustBelowOne, 4)]
    [InlineData(double.PositiveInfinity, Boundaries.JustBelowOne, 4)]
    public void Irregularity_EnablesAnEarlyTerminalOnlyWhenTheDrawIsBelowIt(double irregularity, double draw, int expectedDepth)
    {
        var searchSpace = CreateBinarySearchSpace(maximumLength: 7, maximumDepth: 4);
        var creator = new BalancedTreeCreator
        {
            Irregularity = irregularity,
            RequestedLengthDistribution = new FixedDistribution<int>(7)
        };
        var draws = Enumerable.Repeat(Boundaries.JustBelowOne, 20).ToArray();
        // The first two draws choose expansion positions. The third can allow an early terminal.
        draws[2] = draw;

        var expression = creator.CreateCandidate(new SequenceRandomNumberGenerator(draws), searchSpace);

        expression.Length.ShouldBe(7);
        expression.Depth.ShouldBe(expectedDepth);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    // Each budget is invalid below one and above the search space limit: -1, 0 and one past the limit.
    [Theory]
    [InlineData(-1, 3, "maximumLength")]
    [InlineData(0, 3, "maximumLength")]
    [InlineData(8, 3, "maximumLength")]
    [InlineData(7, -1, "maximumDepth")]
    [InlineData(7, 0, "maximumDepth")]
    [InlineData(7, 4, "maximumDepth")]
    public void CreateSubtree_IdentifiesTheInvalidBudget(int maximumLength, int maximumDepth, string expectedParameter)
    {
        var searchSpace = CreateBinarySearchSpace(maximumLength: 7, maximumDepth: 3);

        var error = Should.Throw<ArgumentOutOfRangeException>(() =>
            BalancedTreeCreator.CreateSubtree(
                new SequenceRandomNumberGenerator(),
                searchSpace,
                maximumLength,
                maximumDepth));

        error.ParamName.ShouldBe(expectedParameter);
    }

    [Fact]
    public void CreateSubtree_RejectsARequestThatFitsTheSearchSpaceButExceedsTheSubtreeBudget()
    {
        var space = new ExpressionTreeSearchSpace(7, 7, [Symbols.Negation], ["x0"], constants: []);

        var error = Should.Throw<ArgumentOutOfRangeException>(() =>
            BalancedTreeCreator.CreateSubtree(new SequenceRandomNumberGenerator(), space, maximumLength: 3,
                maximumDepth: 3, requestedLength: 4));

        error.ParamName.ShouldBe("requestedLength");
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(20, 10)]
    [InlineData(1_000_000, 2)]
    public void Create_WithHugeMaximumLengthAndSmallOrShallowTree_DoesNotOverAllocate(
        int requestedLength, int maximumDepth)
    {
        var space = new ExpressionTreeSearchSpace(
            maximumLength: int.MaxValue,
            maximumDepth: maximumDepth,
            operations: [Symbols.Addition, Symbols.Negation],
            variables: ["x0"],
            constants: []);

        var tree = BalancedTreeCreator.Create(
            RandomNumberGenerator.Create(42), space, requestedLength: requestedLength, irregularity: 0.25);

        space.Contains(tree).ShouldBeTrue();
        tree.Depth.ShouldBeLessThanOrEqualTo(maximumDepth);
    }

    [Theory]
    [InlineData(128)]
    [InlineData(129)]
    [InlineData(300)]
    public void Create_AcrossStackAndPoolLevelThresholds_IsDeterministicAndValid(int requestedLength)
    {
        var space = new ExpressionTreeSearchSpace(
            maximumLength: 400,
            maximumDepth: 20,
            operations: [Symbols.Addition, Symbols.Multiplication, Symbols.Negation],
            variables: ["x0", "x1"],
            constants: []);
        var reweighted = space with { SelectionWeights = space.Symbols.Select((_, i) => i + 1.0).ToValueArray() };

        var firstRng = RandomNumberGenerator.Create(77 + requestedLength);
        var first = BalancedTreeCreator.Create(firstRng, space, requestedLength: requestedLength, irregularity: 0.2);
        var secondRng = RandomNumberGenerator.Create(77 + requestedLength);
        var second = BalancedTreeCreator.Create(secondRng, space, requestedLength: requestedLength, irregularity: 0.2);

        first.ShouldBe(second);
        firstRng.NextUInt64().ShouldBe(secondRng.NextUInt64());
        space.Contains(first).ShouldBeTrue();

        var weightedTree = BalancedTreeCreator.Create(
            RandomNumberGenerator.Create(77 + requestedLength), reweighted, requestedLength: requestedLength, irregularity: 0.2);
        reweighted.Contains(weightedTree).ShouldBeTrue();
    }

    private static ExpressionTreeSearchSpace CreateBinarySearchSpace(int maximumLength, int maximumDepth)
    {
        return new ExpressionTreeSearchSpace(
            maximumLength,
            maximumDepth,
            operations: [Symbols.Addition],
            variables: ["x0"],
            constants: []);
    }

    private sealed record FixedDistribution<T>(T Value) : IDistribution<T>
    {
        public T Sample(IRandomNumberGenerator random)
        {
            return Value;
        }
    }
}
