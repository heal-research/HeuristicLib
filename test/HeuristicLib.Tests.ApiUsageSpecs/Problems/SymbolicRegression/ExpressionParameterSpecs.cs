using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.SymbolicRegression;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.SymbolicRegression;

// Shows how a formula says which numbers are fixed, which are adjustable and which belong together, and how to read and
// change the adjustable ones.
public class ExpressionParameterSpecs
{
    [Fact]
    public void WritingFixedIndependentAndSharedNumbers()
    {
        var x = Variable("x");
        var y = Variable("y");
        var a = Parameter("a", 1.0);
        var offset = Parameter(0.0);

        var expression = (a * x + a * y + offset + offset + Constant(2.0)).Build();

        // The name makes both uses of `a` one number. Each use of the unnamed offset has its own.
        expression.GetParameters().Count.ShouldBe(3);
        expression.GetParameter<double>("a").Value.ShouldBe(1.0);
    }

    [Fact]
    public void ChangingValues()
    {
        var expression = (Parameter("a", 1.0) * Variable("x") + Parameter("b", 0.0)).Build();

        var byName = expression.WithParameter("a", 2.0);

        double[] values = expression.GetParameters<double>().GetValues();
        values[1] = 5.0;
        var byPosition = expression.WithParameterValues(values);

        var entry = expression.GetParameters<double>().Single(parameter => parameter.Name == "b");
        var byEntry = expression.WithParameter(entry, 5.0);

        byName.ToInfixString().ShouldBe("((2 * x) + 0)");
        byPosition.ToInfixString().ShouldBe("((1 * x) + 5)");
        byEntry.ShouldBe(byPosition);
        expression.ToInfixString().ShouldBe("((1 * x) + 0)");
    }

    [Fact]
    public void LimitingAValue()
    {
        var expression = (Variable("x") / Parameter("width", 1.0, minimum: 0.1)).Build();

        var (minimum, maximum) = expression.GetParameters<double>().GetBounds();

        minimum.ShouldBe([0.1]);
        maximum.ShouldBe([double.PositiveInfinity]);
        Should.Throw<ArgumentException>(() => expression.WithParameter("width", 0.0));
    }

    [Fact]
    public void ComposingAFunctionWithItsOwnParameters()
    {
        var peak = Symbols.Define("peak", x =>
        {
            var distance = (x - Parameter("mean", 0.0)) / Parameter("width", 1.0, minimum: 0.01);
            return Exp(Constant(-0.5) * Square(distance));
        });

        var expression = (peak.Call(Variable("x")) + peak.Call(Variable("x"))).Build();
        var second = expression.RootPoint.Child(1);

        // Each call has its own mean and width.
        var moved = expression.WithParameter(second, "mean", 3.0);

        moved.ToInfixString().ShouldBe("(peak(x, 0, 1) + peak(x, 3, 1))");
        var result = new double[1];
        moved.Evaluate([3.0], result, observationCount: 1);
        result[0].ShouldBe(Math.Exp(-4.5) + 1.0, tolerance: 1e-12);
    }

    [Fact]
    public void SharingAParameterBetweenCalls()
    {
        var scale = Symbols.Define("scale", (x, factor) => x * factor);
        var factor = Parameter("factor", 2.0);

        var expression = (scale.Call(Variable("x"), factor) + scale.Call(Variable("y"), factor)).Build();

        expression.WithParameter("factor", 3.0).ToInfixString().ShouldBe("(scale(x, 3) + scale(y, 3))");
    }

    [Fact]
    public void MovingAPartIntoAnotherExpression()
    {
        var source = (Parameter("a", 1.0) * Variable("x") + Parameter("b", 5.0)).Build();
        var target = (Parameter("a", 2.0) * Variable("y") + Variable("z")).Build();

        var part = source.RootPoint.Child(0).ToExpression();
        var combined = target.RootPoint.Child(1).ReplaceWith(part);

        // The target still uses `a`, so its value wins.
        part.ToInfixString().ShouldBe("(1 * x)");
        combined.ToInfixString().ShouldBe("((2 * y) + (2 * x))");
    }

    [Fact]
    public void SearchingWithASharedParameterAndAFunctionOfOnesOwn()
    {
        var shifted = Symbols.Define("shifted", x => x + Parameter("shift", 0.0));

        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 15,
            maximumDepth: 5,
            operations: [.. Symbols.MinimalOperations, shifted],
            variables: ["x"],
            constants: [Symbols.Parameter("rate", new UniformDoubleDistribution(0.0, 1.0), minimum: 0.0), Symbols.Constant(Math.PI, "pi")]);

        var expression = new BalancedTreeCreator().CreateCandidate(RandomNumberGenerator.Create(42), searchSpace);

        searchSpace.Contains(expression).ShouldBeTrue();
    }

    [Fact]
    public void WritingACreatorAndAMutatorOfOnesOwn()
    {
        var searchSpace = new ExpressionTreeSearchSpace(
            maximumLength: 3,
            maximumDepth: 2,
            operations: Symbols.MinimalOperations,
            variables: ["x"],
            constants: [Symbols.Parameter("k", 1.0)]);
        var random = RandomNumberGenerator.Create(42);

        var expression = new PairCreator().CreateCandidate(random, searchSpace);
        var mutated = new TerminalMutator().MutateCandidate(expression, random, searchSpace);

        searchSpace.Contains(expression).ShouldBeTrue();
        searchSpace.Contains(mutated).ShouldBeTrue();
        mutated.Root.Symbol.ShouldBe(expression.Root.Symbol);
    }

    // Nothing of the parent stays, so the value of `k` can only come from the source.
    [Fact]
    public void ReplacingANodeKeepsTheValueOfASharedParameter()
    {
        var searchSpace = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, Symbols.Parameter("k", 1.0)]);
        var random = RandomNumberGenerator.Create(42);
        var parent = new PairCreator().CreateCandidate(random, searchSpace).WithParameter("k", 5.0);

        var node = searchSpace.SelectSymbol(arity: 0, random).CreateNode(random);
        var offspring = parent.RootPoint.ReplaceWith(ExpressionTree.FromNode(node, random, source: parent));

        offspring.ToInfixString().ShouldBe("5");
    }

    [Fact]
    public void PerturbingOccurrencesOfOnesChoice()
    {
        var step = new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0));
        var number = Symbols.Parameter(10.0, perturbation: step);
        var parent = (Parameter(number) * Variable("x") + Parameter(number)).Build();

        var deepest = parent.RootPoint.TraversePreOrder().Where(point => point.Depth == 2).ToArray();
        var offspring = LocalPerturbationMutator.Mutate(parent, RandomNumberGenerator.Create(42), deepest);

        offspring.ToInfixString().ShouldBe("((11 * x) + 10)");
    }

    private sealed record PairCreator : SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace>
    {
        public override ExpressionTree CreateCandidate(IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
        {
            var left = searchSpace.SelectSymbol(arity: 0, random).CreateNode(random);
            var right = searchSpace.SelectSymbol(arity: 0, random).CreateNode(random);
            var root = searchSpace.SelectSymbol(arity: 2, random).CreateNode(random, left, right);
            return ExpressionTree.FromNode(root, random);
        }
    }

    // Replaces one terminal, or changes the data of all of them.
    private sealed record TerminalMutator : SingleCandidateMutator<ExpressionTree, ExpressionTreeSearchSpace>
    {
        public override ExpressionTree MutateCandidate(ExpressionTree parent, IRandomNumberGenerator random, ExpressionTreeSearchSpace searchSpace)
        {
            var terminals = parent.RootPoint.TraversePreOrder().Where(point => point.Node.Arity == 0).ToArray();
            if (random.NextDouble() < 0.5)
                return LocalPerturbationMutator.Mutate(parent, random, terminals);

            var node = searchSpace.SelectSymbol(arity: 0, random).CreateNode(random);
            return terminals[random.NextInt(terminals.Length)].ReplaceWith(ExpressionTree.FromNode(node, random, source: parent));
        }
    }
}
