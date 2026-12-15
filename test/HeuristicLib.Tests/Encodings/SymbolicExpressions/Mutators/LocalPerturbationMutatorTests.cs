using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators.SymbolicExpressionMutators;

public sealed class LocalPerturbationMutatorTests
{
    // The default policy partitions the draw by the two eligible points in preorder.
    [Theory]
    [InlineData(0.0, "(11 + (9 * 20))")]
    [InlineData(0.49999999999999994, "(11 + (9 * 20))")] // Math.BitDecrement(0.5)
    [InlineData(0.5, "(10 + (9 * 21))")]
    [InlineData(Boundaries.JustBelowOne, "(10 + (9 * 21))")]
    public void MutateCandidate_SelectsOneOfTheEligiblePointsByDefault(double draw, string expectedTree)
    {
        var constant = new EvolvableConstantSymbol(
            new UniformDoubleDistribution(-1.0, 1.0),
            new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0)));
        var space = new ExpressionTreeSearchSpace(5, 3,
            [Symbols.Addition, Symbols.Multiplication, new FixedConstantSymbol(9.0), constant]);
        var parent = (Constant(10.0, constant) + FixedConstant(9.0) * Constant(20.0, constant)).Build(space);
        var fixedNode = parent.Root.GetChild(1).GetChild(0);
        const double nextDraw = 0.625;
        var random = new SequenceRandomNumberGenerator(draw, nextDraw);

        var offspring = new LocalPerturbationMutator().MutateCandidate(parent, random, space);

        offspring.ToInfixString().ShouldBe(expectedTree);
        offspring.Root.GetChild(1).GetChild(0).ShouldBeSameAs(fixedNode);
        space.Contains(offspring).ShouldBeTrue();
        random.NextDouble().ShouldBe(nextDraw);
    }

    [Fact]
    public void Mutate_UsesTheOriginatingEvolvableConstantSymbol()
    {
        var narrow = new EvolvableConstantSymbol(new UniformDoubleDistribution(-1, 1), new ResampleInitialNumericPerturbation());
        var broad = new EvolvableConstantSymbol(new UniformDoubleDistribution(100, 200), new ResampleInitialNumericPerturbation());
        var parent = Constant(0.0, narrow).Build();

        var result = LocalPerturbationMutation.Mutate(parent, new SequenceRandomNumberGenerator(0.0, 0.75), new OneLocalPerturbationTarget());

        var constant = result.Root.ShouldBeOfType<NumericConstantExpressionNode>();
        constant.Symbol.ShouldBe(narrow);
        constant.Value.ShouldBe(0.5);
        constant.ShouldNotBe(new NumericConstantExpressionNode(broad, 0.5));
    }

    [Fact]
    public void MutateCandidate_ReturnsTheOriginalTreeWhenAllSelectedNodesRemainEqual()
    {
        var variables = new VariableSymbol(["x0"]);
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, variables]);
        var parent = (Variable("x0", variables) + Variable("x0", variables)).Build(space);

        var result = new LocalPerturbationMutator(LocalPerturbationTargets.All)
            .MutateCandidate(parent, new SequenceRandomNumberGenerator(), space);

        result.ShouldBeSameAs(parent);
    }

    [Fact]
    public void Mutate_PreservesAggregateContainmentForAnOriginSpanningSeparateVariableSymbols()
    {
        var origin = new VariableSymbol(["x0", "x1"]);
        var parent = new ExpressionTree(new VariableExpressionNode(origin, "x0"));
        var searchSpace = new ExpressionTreeSearchSpace(1, 1,
        [
            new VariableSymbol(["x0"]),
            new VariableSymbol(["x1"])
        ]);

        var offspring = new LocalPerturbationMutator().MutateCandidate(
            parent,
            new SequenceRandomNumberGenerator(0.0, 0.9),
            searchSpace);

        searchSpace.Contains(parent).ShouldBeTrue();
        offspring.ToInfixString().ShouldBe("x1");
        searchSpace.Contains(offspring).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_AllRebuildsAffectedPathsAndSharesUnaffectedBranches()
    {
        var constant = new EvolvableConstantSymbol(
            new UniformDoubleDistribution(-1.0, 1.0),
            new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0)));
        var parent = (Variable("x0") + Constant(1.0, constant) * Constant(2.0, constant)).Build();

        var result = LocalPerturbationMutation.Mutate(
            parent,
            new SequenceRandomNumberGenerator(0.0, 0.0),
            LocalPerturbationTargets.All);

        result.ToInfixString().ShouldBe("(x0 + (2 * 3))");
        result.Length.ShouldBe(parent.Length);
        result.Depth.ShouldBe(parent.Depth);
        var resultRoot = result.Root.ShouldBeOfType<BinaryExpressionNode>();
        var parentRoot = parent.Root.ShouldBeOfType<BinaryExpressionNode>();
        resultRoot.Left.ShouldBeSameAs(parentRoot.Left);
        parent.ToInfixString().ShouldBe("(x0 + (1 * 2))");
    }

    [Fact]
    public void Mutate_ReturnsTheOriginalTreeWhenNoNodeSupportsLocalPerturbation()
    {
        var parent = FixedConstant(1.0).Build();

        var result = LocalPerturbationMutation.Mutate(
            parent,
            new SequenceRandomNumberGenerator(),
            LocalPerturbationTargets.One);

        result.ShouldBeSameAs(parent);
    }

    [Theory]
    [InlineData(double.NaN, 0.0, 0.0, 0, 0)]
    [InlineData(double.NegativeInfinity, 0.0, 0.0, 0, 0)]
    [InlineData(Boundaries.JustBelowZero, 0.0, 0.0, 0, 0)]
    [InlineData(0.0, 0.0, 0.0, 0, 0)]
    [InlineData(Boundaries.JustAboveZero, 0.0, 0.0, 1, 1)]
    [InlineData(0.5, 0.49999999999999994, 0.5, 1, 0)]
    [InlineData(0.5, 0.5, 0.49999999999999994, 0, 1)]
    [InlineData(Boundaries.JustBelowOne, Boundaries.JustBelowOne, Boundaries.JustBelowOne, 0, 0)]
    [InlineData(1.0, Boundaries.JustBelowOne, Boundaries.JustBelowOne, 1, 1)]
    [InlineData(Boundaries.JustAboveOne, Boundaries.JustBelowOne, Boundaries.JustBelowOne, 1, 1)]
    [InlineData(double.PositiveInfinity, Boundaries.JustBelowOne, Boundaries.JustBelowOne, 1, 1)]
    public void Each_UsesAnIndependentThresholdForEveryEligibleNode(
        double probability, double leftDraw, double rightDraw, int leftChange, int rightChange)
    {
        var constant = new EvolvableConstantSymbol(
            new UniformDoubleDistribution(-1.0, 1.0),
            new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0)));
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, constant]);
        var parent = (Constant(1.0, constant) + Constant(2.0, constant)).Build(space);

        var result = new LocalPerturbationMutator(probability)
            .MutateCandidate(parent, new SequenceRandomNumberGenerator(leftDraw, rightDraw), space);

        var root = result.Root.ShouldBeOfType<BinaryExpressionNode>();
        root.Left.ShouldBeOfType<NumericConstantExpressionNode>().Value.ShouldBe(1.0 + leftChange);
        root.Right.ShouldBeOfType<NumericConstantExpressionNode>().Value.ShouldBe(2.0 + rightChange);
        if (leftChange == 0 && rightChange == 0)
            result.ShouldBeSameAs(parent);
    }
}
