using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Mutators;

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
        var constant = Symbols.Parameter(
            new UniformDoubleDistribution(-1.0, 1.0),
            perturbation: new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0)));
        var space = new ExpressionTreeSearchSpace(5, 3,
            [Symbols.Addition, Symbols.Multiplication, Symbols.Constant(9.0), constant]);
        var parent = (Parameter(constant, 10.0) + Constant(9.0) * Parameter(constant, 20.0)).Build(space);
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
    public void Mutate_UsesTheOriginatingParameterSymbol()
    {
        var narrow = Symbols.Parameter(new UniformDoubleDistribution(-1, 1), perturbation: new ResampleInitialNumericPerturbation());
        var broad = Symbols.Parameter(new UniformDoubleDistribution(100, 200), perturbation: new ResampleInitialNumericPerturbation());
        var parent = Parameter(narrow, 0.0).Build();

        var result = LocalPerturbationMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.0, 0.75), new OneLocalPerturbationTarget());

        var constant = result.Root.ShouldBeAssignableTo<ExpressionNode<double>>();
        constant.Symbol.ShouldBe(narrow);
        constant.Value.ShouldBe(0.5);
        constant.ShouldNotBe(broad.CreateNode(0.5));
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
        var parent = ExpressionTree.FromNode(origin.CreateNode("x0"));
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
        var constant = Symbols.Parameter(
            new UniformDoubleDistribution(-1.0, 1.0),
            perturbation: new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0)));
        var parent = (Variable("x0") + Parameter(constant, 1.0) * Parameter(constant, 2.0)).Build();

        var result = LocalPerturbationMutator.Mutate(
            parent,
            new SequenceRandomNumberGenerator(0.0, 0.0),
            LocalPerturbationTargets.All);

        result.ToInfixString().ShouldBe("(x0 + (2 * 3))");
        result.Length.ShouldBe(parent.Length);
        result.Depth.ShouldBe(parent.Depth);
        var resultRoot = result.Root;
        var parentRoot = parent.Root;
        resultRoot.GetChild(0).ShouldBeSameAs(parentRoot.GetChild(0));
        parent.ToInfixString().ShouldBe("(x0 + (1 * 2))");
    }

    [Fact]
    public void Mutate_ReturnsTheOriginalTreeWhenNoNodeSupportsLocalPerturbation()
    {
        var parent = Constant(1.0).Build();

        var result = LocalPerturbationMutator.Mutate(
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
        var constant = Symbols.Parameter(
            new UniformDoubleDistribution(-1.0, 1.0),
            perturbation: new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0)));
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, constant]);
        var parent = (Parameter(constant, 1.0) + Parameter(constant, 2.0)).Build(space);

        var result = new LocalPerturbationMutator(probability)
            .MutateCandidate(parent, new SequenceRandomNumberGenerator(leftDraw, rightDraw), space);

        var root = result.Root;
        root.GetChild(0).ShouldBeAssignableTo<ExpressionNode<double>>().Value.ShouldBe(1.0 + leftChange);
        root.GetChild(1).ShouldBeAssignableTo<ExpressionNode<double>>().Value.ShouldBe(2.0 + rightChange);
        if (leftChange == 0 && rightChange == 0)
            result.ShouldBeSameAs(parent);
    }

    // The shared number is one of two targets, however often it occurs.
    [Theory]
    [InlineData(0.49999999999999994, "((11 * 2) + ((11 * 3) + 20))")] // Math.BitDecrement(0.5)
    [InlineData(0.5, "((10 * 2) + ((10 * 3) + 21))")]
    public void Mutate_TreatsASharedNumberAsOneTargetAndChangesAllItsUses(double draw, string expected)
    {
        var step = new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0));
        var shared = Parameter(Symbols.Parameter("k", 10.0, perturbation: step));
        var parent = (shared * Constant(2.0) + (shared * Constant(3.0) + Parameter(Symbols.Parameter(20.0, perturbation: step)))).Build();

        var offspring = LocalPerturbationMutator.Mutate(parent, new SequenceRandomNumberGenerator(draw, 0.0), LocalPerturbationTargets.One);

        offspring.ToInfixString().ShouldBe(expected);
        parent.ToInfixString().ShouldBe("((10 * 2) + ((10 * 3) + 20))");
    }

    [Fact]
    public void Mutate_ChangesTheNumbersInsideAnOccurrenceTogether()
    {
        var step = new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0));
        var line = Symbols.Define("line", x => Parameter(Symbols.Parameter("slope", 10.0, perturbation: step)) * x + Parameter(Symbols.Parameter("offset", 20.0, perturbation: step)));
        var parent = line.Call(Constant(1.0)).Build();

        var offspring = LocalPerturbationMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.0, 0.0), LocalPerturbationTargets.All);

        offspring.GetParameters<double>().GetValues().ShouldBe([11.0, 21.0]);
        parent.GetParameters<double>().GetValues().ShouldBe([10.0, 20.0]);
    }

    // Every number moves by one, so each target shows that it changed and kept its changed children.
    [Fact]
    public void Mutate_AllChangesTargetsThatLieInsideOtherTargets()
    {
        var step = new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0));
        var scaled = Symbols.Define("scaled", x => Parameter(Symbols.Parameter("slope", 10.0, perturbation: step)) * x);
        var number = Parameter(Symbols.Parameter(20.0, perturbation: step));
        var shared = Parameter(Symbols.Parameter("k", 30.0, perturbation: step));
        var variable = Variable("x", new VariableSymbol(["x", "y"]));
        var parent = (scaled.Call(scaled.Call(number)) + scaled.Call(shared) * scaled.Call(variable) + shared).Build();
        var random = new SequenceRandomNumberGenerator(0.75); // Only the variable draws.

        var offspring = LocalPerturbationMutator.Mutate(parent, random, LocalPerturbationTargets.All);

        offspring.ToInfixString().ShouldBe("((scaled(scaled(21, 11), 11) + (scaled(31, 11) * scaled(y, 11))) + 31)");
        parent.ToInfixString().ShouldBe("((scaled(scaled(20, 10), 10) + (scaled(30, 10) * scaled(x, 10))) + 30)");
    }

    [Fact]
    public void Mutate_OfGivenPointsPerturbsRepeatedPointsAndSharedNumbersOnce()
    {
        var step = new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0));
        var shared = Parameter(Symbols.Parameter("k", 10.0, perturbation: step));
        var number = Parameter(Symbols.Parameter(20.0, perturbation: step));
        var parent = (shared * number + shared * number + Constant(5.0)).Build();
        var sum = parent.RootPoint.Child(0);
        ExpressionPoint[] points = [sum.Child(1).Child(0), sum.Child(0).Child(0), sum.Child(0).Child(1), sum.Child(0).Child(1), parent.RootPoint, parent.RootPoint.Child(1)];

        var offspring = LocalPerturbationMutator.Mutate(parent, new SequenceRandomNumberGenerator(), points);

        offspring.ToInfixString().ShouldBe("(((11 * 21) + (11 * 20)) + 5)");
        LocalPerturbationMutator.Mutate(parent, new SequenceRandomNumberGenerator(), [parent.RootPoint]).ShouldBeSameAs(parent);
        LocalPerturbationMutator.Mutate(parent, new SequenceRandomNumberGenerator(), points: []).ShouldBeSameAs(parent);
        Should.Throw<ArgumentException>(() => LocalPerturbationMutator.Mutate(offspring, new SequenceRandomNumberGenerator(), points));
    }

    [Fact]
    public void Mutate_AllChangesACustomSymbolAndTheNumberInsideIt()
    {
        var step = new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0));
        var parent = Apply(new StepSymbol(), 5, Parameter(Symbols.Parameter(20.0, perturbation: step))).Build();

        var offspring = LocalPerturbationMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.0), LocalPerturbationTargets.All);

        offspring.ToInfixString().ShouldBe("step(6, 21)");
    }

    // The draws select the outer call and the number, and leave the inner call alone.
    [Fact]
    public void Mutate_EachKeepsAnUnselectedTargetBetweenSelectedOnes()
    {
        var step = new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0));
        var scaled = Symbols.Define("scaled", x => Parameter(Symbols.Parameter("slope", 10.0, perturbation: step)) * x);
        var parent = scaled.Call(scaled.Call(Parameter(Symbols.Parameter(20.0, perturbation: step)))).Build();
        var random = new SequenceRandomNumberGenerator(0.25, 0.75, 0.25);

        var offspring = LocalPerturbationMutator.Mutate(parent, random, LocalPerturbationTargets.Each(0.5));

        offspring.ToInfixString().ShouldBe("scaled(scaled(21, 10), 11)");
    }

    private sealed record StepSymbol() : Symbol<int>("step", 1)
    {
        public override bool SupportsLocalPerturbation => true;

        protected override int CreateValue(IRandomNumberGenerator random) => 0;

        protected override bool TryPerturbValue(int value, IRandomNumberGenerator random, out int perturbed)
        {
            perturbed = value + 1;
            return true;
        }

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter) => emitter.EmitChild(0);
    }
}
