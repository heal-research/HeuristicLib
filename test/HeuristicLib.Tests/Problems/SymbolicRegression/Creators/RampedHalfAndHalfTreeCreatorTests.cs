using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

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
        var space = new ExpressionTreeSearchSpace(lengthLimit, depthLimit, [Symbols.Addition, Symbols.Variable(["x0"])]);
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
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, Symbols.Variable(["x0"])]);
        var creator = new RampedHalfAndHalfTreeCreator { MinimumDepth = 2, MaximumDepth = 2 };
        var random = new SequenceRandomNumberGenerator(0.99, 0.99, 0.99, 0.99, 0.99, 0.99);

        var expressions = creator.Create(2, random, space);

        expressions.Select(tree => tree.Length).ShouldBe([3, 1]);
    }

    [Fact]
    public void Create_RejectsANegativeCandidateCount()
    {
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, Symbols.Variable(["x0"])]);
        var creator = new RampedHalfAndHalfTreeCreator();

        var error = Should.Throw<ArgumentOutOfRangeException>(() =>
            creator.Create(-1, RandomNumberGenerator.Create(123), space));

        error.ParamName.ShouldBe("count");
    }

    [Fact]
    public void Create_HandlesTerminalOnlySearchSpaces()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 15, maximumDepth: 4,
            symbols: [Symbols.Variable(["x0"])]);

        var expressions = new RampedHalfAndHalfTreeCreator().Create(
            4,
            RandomNumberGenerator.Create(123),
            searchSpace);

        expressions.Count.ShouldBe(4);
        expressions.All(expression => expression.Length == 1 && expression.Depth == 1).ShouldBeTrue();
        expressions.All(searchSpace.Contains).ShouldBeTrue();
    }

    // The largest number also stands for an impossible length.
    [Theory]
    [InlineData(15)]
    [InlineData(int.MaxValue)]
    public void Validate_RejectsARampWithoutOperations(int maximumLength)
    {
        var searchSpace = new ExpressionTreeSearchSpace(maximumLength, 4, [Symbols.Variable(["x0"])]);

        FullTreeCreator.GetMaximumFeasibleDepth(searchSpace).ShouldBe(1);
        SearchConfigurationValidation.Validate(new RampedHalfAndHalfTreeCreator { MinimumDepth = 1, MaximumDepth = 4 }, searchSpace).Diagnostics
            .ShouldHaveSingleItem().Message.ShouldContain("must not exceed 1");
    }

    // The start has no full tree at any depth, but the other category has one at each. Only the depths of the ramp matter.
    [Fact]
    public void Validate_LooksAtNoDepthBelowTheRamp()
    {
        var (model, other) = (new Nonterminal("model"), new Nonterminal("other"));
        var grammar = new ExpressionGrammar(model, [model.Produces(Variable("x") + Sin(other)), .. other.ProducesAny(Variable("x"), Sin(other))]);
        var creator = new RampedHalfAndHalfTreeCreator { MinimumDepth = 1, MaximumDepth = 4 };
        SearchConfigurationValidation.Validate(creator, new ExpressionTreeSearchSpace(20, 20, grammar: grammar)).Diagnostics
            .ShouldHaveSingleItem().Message.ShouldContain("finds no depth in its range");
        Measure(20);

        ((double)Measure(10_000) / Measure(20)).ShouldBeInRange(0.5, 2.0);

        long Measure(int limit)
        {
            var searchSpace = new ExpressionTreeSearchSpace(limit, limit, grammar: grammar);
            var before = GC.GetAllocatedBytesForCurrentThread();
            SearchConfigurationValidation.Validate(creator, searchSpace).IsValid.ShouldBeFalse();
            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }
}
