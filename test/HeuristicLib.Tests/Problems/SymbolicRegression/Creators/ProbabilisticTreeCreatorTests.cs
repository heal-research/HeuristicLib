using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Creators;

public sealed class ProbabilisticTreeCreatorTests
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
        var creator = new ProbabilisticTreeCreator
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
        var creator = new ProbabilisticTreeCreator { RequestedLengthDistribution = new FixedDistribution<int>(requestedLength) };

        var error = Should.Throw<ArgumentOutOfRangeException>(() =>
            creator.CreateCandidate(new SequenceRandomNumberGenerator(), space));

        error.ParamName.ShouldBe("requestedLength");
    }

    [Fact]
    public void Create_ExpandsRandomFrontierPositionsUntilTheRequestedLengthIsReached()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 5,
            maximumDepth: 3,
            operations: [Symbols.Addition],
            variables: ["x0"],
            constants: []);
        // Selecting from singleton symbol sets is deterministic and does not consume random values.
        var random = new SequenceRandomNumberGenerator(
            0.99, // Expand the root's right child.
            0.0,  // Complete the remaining frontier positions.
            0.0,
            0.0);

        var expression = ProbabilisticTreeCreator.Create(random, searchSpace, requestedLength: 5);

        expression.ToInfixString().ShouldBe("(x0 + (x0 + x0))");
        expression.Length.ShouldBe(5);
        expression.Depth.ShouldBe(3);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Create_AllowsTheOriginalPtc2ArityOvershoot()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 5,
            maximumDepth: 3,
            operations: [Symbols.Addition],
            variables: ["x0"],
            constants: []);

        var expression = ProbabilisticTreeCreator.Create(
            RandomNumberGenerator.Create(123),
            searchSpace,
            requestedLength: 4);

        expression.Length.ShouldBe(5);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void Create_DoesNotExceedTheSearchSpaceWhenArityCannotReachTheRequestedLength()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 4,
            maximumDepth: 3,
            operations: [Symbols.Addition],
            variables: ["x0"],
            constants: []);

        var expression = ProbabilisticTreeCreator.Create(
            RandomNumberGenerator.Create(123),
            searchSpace,
            requestedLength: 4);

        expression.Length.ShouldBe(3);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 7)]
    public void Create_StopsExpandingAtTheMaximumDepth(int maximumDepth, int expectedLength)
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 15,
            maximumDepth: maximumDepth,
            operations: [Symbols.Addition],
            variables: ["x0"],
            constants: []);

        var expression = ProbabilisticTreeCreator.Create(
            RandomNumberGenerator.Create(123),
            searchSpace,
            requestedLength: 15);

        expression.Length.ShouldBe(expectedLength);
        expression.Depth.ShouldBe(maximumDepth);
        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Theory]
    [InlineData(false, 0, 1)]
    [InlineData(true, 1, 2)]
    public void Create_UsesOnlyRootSymbolsThatFitTheAvailableNodes(bool allowUnary, int expectedArity, int expectedLength)
    {
        OperationSymbol[] operations = allowUnary ? [Symbols.Addition, Symbols.Negation] : [Symbols.Addition];
        var space = new ExpressionTreeSearchSpace(2, 3, operations, ["x0"], constants: []);
        var random = new SequenceRandomNumberGenerator(0.0, 0.0, 0.0);

        var expression = ProbabilisticTreeCreator.Create(random, space, requestedLength: 2);

        expression.Root.Arity.ShouldBe(expectedArity);
        expression.Length.ShouldBe(expectedLength);
        space.Contains(expression).ShouldBeTrue();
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
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 7,
            maximumDepth: 3,
            operations: [Symbols.Addition],
            variables: ["x0"],
            constants: []);

        var error = Should.Throw<ArgumentOutOfRangeException>(() =>
            ProbabilisticTreeCreator.CreateSubtree(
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
            ProbabilisticTreeCreator.CreateSubtree(new SequenceRandomNumberGenerator(), space, maximumLength: 3,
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

        var tree = ProbabilisticTreeCreator.Create(
            RandomNumberGenerator.Create(42), space, requestedLength: requestedLength);

        space.Contains(tree).ShouldBeTrue();
        tree.Depth.ShouldBeLessThanOrEqualTo(maximumDepth);
    }

    [Theory]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(129)]
    [InlineData(300)]
    public void Create_AcrossStackAndPoolExtensionThresholds_IsDeterministicAndValid(int requestedLength)
    {
        var space = new ExpressionTreeSearchSpace(
            maximumLength: 400,
            maximumDepth: 20,
            operations: [Symbols.Addition, Symbols.Multiplication, Symbols.Negation],
            variables: ["x0", "x1"],
            constants: []);

        var firstRng = RandomNumberGenerator.Create(88 + requestedLength);
        var first = ProbabilisticTreeCreator.Create(firstRng, space, requestedLength: requestedLength);
        var secondRng = RandomNumberGenerator.Create(88 + requestedLength);
        var second = ProbabilisticTreeCreator.Create(secondRng, space, requestedLength: requestedLength);

        first.ShouldBe(second);
        firstRng.NextUInt64().ShouldBe(secondRng.NextUInt64());
        space.Contains(first).ShouldBeTrue();
    }

    private sealed record FixedDistribution<T>(T Value) : IDistribution<T>
    {
        public T Sample(IRandomNumberGenerator random)
        {
            return Value;
        }
    }
}
