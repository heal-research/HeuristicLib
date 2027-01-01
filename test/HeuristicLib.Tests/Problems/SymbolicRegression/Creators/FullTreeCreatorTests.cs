using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Creators;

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
        var space = new ExpressionTreeSearchSpace(15, 6, [Symbols.Addition, Symbols.Variable(["x0"])]);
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
            maximumLength: 5, maximumDepth: 4,
            symbols: [Symbols.Addition, Symbols.Negation, Symbols.Variable(["x0"])]);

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
        var space = new ExpressionTreeSearchSpace(6, 3, [Symbols.Addition, Symbols.Negation, Symbols.Variable(["x0"])]);
        const double nextDraw = 0.625;
        var random = new SequenceRandomNumberGenerator([.. draws, nextDraw]);

        var root = FullTreeCreator.CreateSubtreeAtDepth(random, space, maximumLength: 6, depth: 3).Root;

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
        var searchSpace = new ExpressionTreeSearchSpace(15, 4, [Symbols.Addition, Symbols.Variable(["x0"])]);

        Should.Throw<ArgumentOutOfRangeException>(() =>
            new FullTreeCreator { Depth = depth }.CreateCandidate(RandomNumberGenerator.Create(123), searchSpace));
    }

    [Fact]
    public void CreatorExecution_RejectsDepthBeyondTheSearchSpaceMaximum()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 3, maximumDepth: 2,
            symbols: [Symbols.Addition, Symbols.Variable(["x0"])]);

        Should.Throw<ArgumentOutOfRangeException>(() =>
            new FullTreeCreator { Depth = 3 }.CreateCandidate(RandomNumberGenerator.Create(123), searchSpace));
    }

    [Fact]
    public void CreatorExecution_RejectsDepthThatCannotFitWithinTheSearchSpaceLength()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 3, maximumDepth: 3,
            symbols: [Symbols.Addition, Symbols.Variable(["x0"])]);

        Should.Throw<ArgumentException>(() =>
            new FullTreeCreator { Depth = 3 }.CreateCandidate(RandomNumberGenerator.Create(123), searchSpace));
    }

    [Fact]
    public void CreateSubtreeAtDepth_RejectsAnInfeasibleLengthBudget()
    {
        var searchSpace = new ExpressionTreeSearchSpace(15, 4, [Symbols.Addition, Symbols.Variable(["x0"])]);

        var error = Should.Throw<ArgumentException>(() =>
            FullTreeCreator.CreateSubtreeAtDepth(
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
        var searchSpace = new ExpressionTreeSearchSpace(15, 4, [Symbols.Addition, Symbols.Variable(["x0"])]);

        var error = Should.Throw<ArgumentOutOfRangeException>(() =>
            FullTreeCreator.CreateSubtreeAtDepth(
                new SequenceRandomNumberGenerator(),
                searchSpace,
                maximumLength,
                depth));

        error.ParamName.ShouldBe(expectedParameter);
    }

    [Fact]
    public void Create_ReturnsATerminalWhenNoOperationsAreAvailable()
    {
        var searchSpace = new ExpressionTreeSearchSpace(15, 4, [Symbols.Variable(["x0"])]);

        var expression = FullTreeCreator.Create(RandomNumberGenerator.Create(123), searchSpace);

        expression.Root.ShouldBeAssignableTo<ExpressionNode<string>>();
        expression.Length.ShouldBe(1);
        expression.Depth.ShouldBe(1);
    }

    private static void AssertFullAtDepth(ExpressionNode node, int remainingDepth)
    {
        if (remainingDepth == 1)
        {
            node.Arity.ShouldBe(0);
            return;
        }

        node.Arity.ShouldBeGreaterThan(0);
        for (var i = 0; i < node.Arity; i++)
            AssertFullAtDepth(node.GetChild(i), remainingDepth - 1);
    }

    // Only the chosen depth matters. The table must not calculate all others up to the limit.
    [Fact]
    public void AnExplicitDepth_DoesNotLookAtAllOthers()
    {
        var model = new Nonterminal("model");
        var grammar = new ExpressionGrammar(model, model.ProducesAny(ExpressionDraft.Variable("x"), ExpressionDraft.Sin(model)));
        var creator = new FullTreeCreator { Depth = 2 };
        Measure(20);

        ((double)Measure(10_000) / Measure(20)).ShouldBeInRange(0.5, 2.0);

        // Without any limit, only the explicit depth is possible at all.
        Measure(int.MaxValue);

        long Measure(int limit)
        {
            var searchSpace = new ExpressionTreeSearchSpace(limit, limit, grammar: grammar);
            var before = GC.GetAllocatedBytesForCurrentThread();
            SearchConfigurationValidation.Validate(creator, searchSpace).IsValid.ShouldBeTrue();
            creator.CreateCandidate(RandomNumberGenerator.Create(1), searchSpace).Depth.ShouldBe(2);
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }

    // No formula has more than one level, so nobody has to look at the two billion depths below the wanted one.
    [Fact(Timeout = 20_000)]
    public async Task AnImpossibleDepth_IsReportedAtOnce()
    {
        var model = new Nonterminal("model");
        var searchSpace = new ExpressionTreeSearchSpace(int.MaxValue, int.MaxValue, grammar: new ExpressionGrammar(model, [model.Produces(ExpressionDraft.Variable("x"))]));
        var creator = new FullTreeCreator { Depth = int.MaxValue };

        var validation = await Task.Run(() => SearchConfigurationValidation.Validate(creator, searchSpace), TestContext.Current.CancellationToken);

        validation.Diagnostics.ShouldHaveSingleItem().Message.ShouldContain("must be a depth at which the creator can put all leaves");
        creator.TryCreateSubtree(RandomNumberGenerator.Create(1), searchSpace.GetRootPlacement(), out _).ShouldBeFalse();
    }
}
