using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Mutators;

public sealed class NodeReplacementMutatorTests
{
    [Theory]
    [InlineData(1, -2.0)]
    [InlineData(2, -1.0)]
    [InlineData(3, 4.0)]
    public void MutateCandidate_ReplacesAnOperationAndKeepsItsChildrenInOrder(int arity, double expectedValue)
    {
        (FunctionSymbol Original, FunctionSymbol Replacement) symbols = arity switch
        {
            1 => (Symbols.SquareRoot, Symbols.Negation),
            2 => (Symbols.Addition, Symbols.Subtraction),
            3 => (Symbols.Define("sumThree", (a, b, c) => a + b + c), Symbols.Define("subtractSecond", (a, b, c) => a - b + c)),
            _ => throw new ArgumentOutOfRangeException(nameof(arity))
        };
        var variables = new VariableSymbol(["x0", "x1", "x2"]);
        var space = new ExpressionTreeSearchSpace(4, 2, [variables, symbols.Replacement, symbols.Original]);
        var children = Enumerable.Range(0, arity)
            .Select(index => (ExpressionNode)variables.CreateNode($"x{index}"))
            .ToImmutableArray();
        var parent = ExpressionTree.FromNode(symbols.Original.CreateNode(new SequenceRandomNumberGenerator(), children));

        var offspring = new NodeReplacementMutator().MutateCandidate(parent,
            new SequenceRandomNumberGenerator(0.0, 0.0), space);

        offspring.Root.Symbol.ShouldBe(symbols.Replacement);
        offspring.Root.Arity.ShouldBe(arity);
        for (var i = 0; i < children.Length; i++)
            offspring.Root.GetChild(i).ShouldBeSameAs(children[i]);
        offspring.EvaluateRow(("x0", 2.0), ("x1", 3.0), ("x2", 5.0)).ShouldBe(expectedValue);
        space.Contains(offspring).ShouldBeTrue();
        parent.Root.Symbol.ShouldBe(symbols.Original);
    }

    [Theory]
    [InlineData(false, 0.75, 13.0)]
    [InlineData(true, 0.5, 12.0)]
    public void MutateCandidate_SamplesTheReplacementTerminalInitializer(
        bool replaceFixedConstant, double draw, double expectedValue)
    {
        var replacement = Symbols.Parameter(new UniformDoubleDistribution(10.0, 14.0), perturbation: new ResampleInitialNumericPerturbation());
        var space = new ExpressionTreeSearchSpace(1, 1, [replacement]);
        var parent = replaceFixedConstant ? Constant(1.0).Build() : Variable("x0").Build();

        var offspring = new NodeReplacementMutator().MutateCandidate(parent,
            new SequenceRandomNumberGenerator(0.0, draw), space);

        offspring.Root.Symbol.ShouldBe(replacement);
        offspring.EvaluateRow().ShouldBe(expectedValue);
        space.Contains(offspring).ShouldBeTrue();
    }

    // An operator from outside gets the same chances as the fast path, and a whole new formula has no node to replace.
    [Fact]
    public void ThePublicStep_HasTheChancesOfTheMutator()
    {
        const int count = 20_000;
        var space = new ExpressionTreeSearchSpace(
            5, 3, [(Symbols.Subtraction, 1.0), (Symbols.Addition, 3.0), (new VariableSymbol(["x", "y"], [1.0, 4.0]), 2.0), (Symbols.Constant(2.0), 1.0)]);
        var parent = (Variable("x") + Variable("y")).Build();
        var random = RandomNumberGenerator.Create(1);

        var expected = GetShares(() => NodeReplacementMutator.Mutate(parent, random, space));
        var shares = GetShares(() => space.GetPlacement(parent.GetPoint(random.NextInt(parent.Length))).TryReplaceNode(random, out var child) ? child : parent);

        shares.Keys.ShouldBe(expected.Keys, ignoreOrder: true);
        foreach (var (formula, share) in expected)
            shares[formula].ShouldBe(share, 0.015, formula);
        space.GetRootPlacement().TryReplaceNode(random, out _).ShouldBeFalse();

        static Dictionary<string, double> GetShares(Func<ExpressionTree> create)
        {
            return Enumerable.Range(0, count).CountBy(_ => create().ToInfixString()).ToDictionary(entry => entry.Key, entry => (double)entry.Value / count);
        }
    }

    // Two of the large function need too many instructions, which is the only thing that an ordinary search space can reject.
    [Fact]
    public void AFormulaWithTooManyInstructions_IsNoReasonToDrawAgain()
    {
        var large = Symbols.Define("f", t => t + t);
        for (var i = 1; i < 10; i++)
        {
            var inner = large;
            large = Symbols.Define($"f{i}", t => Apply(inner, t) + Apply(inner, t));
        }

        var space = new ExpressionTreeSearchSpace(3, 3, [large, Symbols.Sine, Symbols.Cosine, Symbols.Variable(["x"])]);
        var parent = Sin(Apply(large, Variable("x"))).Build();
        space.HasPlacementRestrictions.ShouldBeFalse();

        var results = Enumerable.Range(0, 300).Select(seed =>
        {
            var random = RandomNumberGenerator.Create(seed);
            var point = parent.GetPoint(random.NextInt(parent.Length));
            return space.GetPlacement(point).TryReplaceNode(random, out var child) ? child : parent;
        });

        results.Select(tree => tree.ToInfixString()).ShouldBe(Enumerable.Range(0, 300).Select(seed => NodeReplacementMutator.Mutate(parent, RandomNumberGenerator.Create(seed), space).ToInfixString()));
        space.Contains(Apply(large, Apply(large, Variable("x"))).Build()).ShouldBeFalse();
    }

    // The rule only judges finished formulas, so a node that it forbids only shows at the end.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ARejectedFormula_LeavesTheOtherNodes(bool hasGrammar)
    {
        var model = new Nonterminal("model");
        var space = new ExpressionTreeSearchSpace(
            3, 3, [Symbols.Sine, Symbols.Cosine, Symbols.Tangent, Symbols.Exponential, Symbols.Variable(["x"])], rules: [new NoWave()],
            grammar: hasGrammar ? new ExpressionGrammar(model, model.ProducesAny(Sin(Variable("x")), Cos(Variable("x")), Tan(Variable("x")), Exp(Variable("x")))) : null);
        var placement = space.GetPlacement(Exp(Variable("x")).Build().RootPoint);

        var children = Enumerable.Range(0, 100).Select(seed => placement.TryReplaceNode(RandomNumberGenerator.Create(seed), out var child) ? child.ToInfixString() : "nothing");

        children.Distinct().ShouldBe(["tan(x)", "exp(x)"], ignoreOrder: true);
    }

    private sealed record NoWave : ExpressionRule
    {
        public override string Description => "neither a sine nor a cosine";

        public override bool IsSatisfiedBy(ExpressionTree tree) => tree.TraversePreOrder().All(node => node.Symbol != Symbols.Sine && node.Symbol != Symbols.Cosine);
    }

    [Fact]
    public void MutateCandidate_ReplacesOnlyTheSelectedNestedOperation()
    {
        var space = new ExpressionTreeSearchSpace(
            5, 3,
            [Symbols.Subtraction, Symbols.Addition, Symbols.Multiplication, Symbols.Variable(["x0", "x1", "x2"])]);
        var parent = (Variable("x0") + Variable("x1") * Variable("x2")).Build(space);
        var originalRight = parent.Root.GetChild(1);
        var random = new SequenceRandomNumberGenerator(0.5, 0.0); // Select the multiplication, then subtraction.

        var offspring = new NodeReplacementMutator().MutateCandidate(parent, random, space);

        offspring.Root.Symbol.ShouldBe(Symbols.Addition);
        offspring.Root.GetChild(0).ShouldBeSameAs(parent.Root.GetChild(0));
        var replacement = offspring.Root.GetChild(1);
        replacement.Symbol.ShouldBe(Symbols.Subtraction);
        replacement.GetChild(0).ShouldBeSameAs(originalRight.GetChild(0));
        replacement.GetChild(1).ShouldBeSameAs(originalRight.GetChild(1));
        offspring.EvaluateRow(("x0", 2.0), ("x1", 3.0), ("x2", 5.0)).ShouldBe(0.0);
        space.Contains(offspring).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_ReplacesVariableWithAnAllowedVariable()
    {
        var searchSpace = CreateSearchSpace(["x0", "x1"]);
        var mutant = NodeReplacementMutator.Mutate(Variable("x0").Build(), new SequenceRandomNumberGenerator(0.0, 0.0, 0.9), searchSpace);

        mutant.ToInfixString().ShouldBe("x1");
        searchSpace.Contains(mutant).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_PreservesAggregateContainmentForANonCanonicalVariableOrigin()
    {
        var origin = new VariableSymbol(["x0", "x1"]);
        var parent = ExpressionTree.FromNode(origin.CreateNode("x0"));
        var searchSpace = new ExpressionTreeSearchSpace(1, 1,
        [
            new VariableSymbol(["x0"]),
            new VariableSymbol(["x1"])
        ]);

        var offspring = NodeReplacementMutator.Mutate(
            parent,
            new SequenceRandomNumberGenerator(0.0, 0.9),
            searchSpace);

        searchSpace.Contains(parent).ShouldBeTrue();
        offspring.ToInfixString().ShouldBe("x1");
        searchSpace.Contains(offspring).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_AllowsNoChangeWhenTheSameVariableIsSampled()
    {
        var parent = Variable("x0").Build();
        var searchSpace = CreateSearchSpace(["x0", "x1"]);
        var mutant = NodeReplacementMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.0, 0.0, 0.0), searchSpace);

        mutant.ToInfixString().ShouldBe("x0");
        searchSpace.Contains(mutant).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_ReplacesFixedConstantsWithAllowedVariables()
    {
        var variableOnly = new ExpressionTreeSearchSpace(1, 1, [new VariableSymbol(["x0"])]);

        var variable = NodeReplacementMutator.Mutate(Constant(100.0).Build(), new SequenceRandomNumberGenerator(0.0, 0.0), variableOnly);

        variable.ToInfixString().ShouldBe("x0");
        variableOnly.Contains(variable).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_UsesVariableTerminalsWhenOnlyVariablesAreAvailable()
    {
        var variables = new ExpressionTreeSearchSpace(1, 1, [new VariableSymbol(["x0", "x1"])]);

        var result = NodeReplacementMutator.Mutate(Variable("x0").Build(), new SequenceRandomNumberGenerator(0.0, 0.9), variables);

        result.ToInfixString().ShouldBe("x1");
        variables.Contains(result).ShouldBeTrue();
    }

    private static ExpressionTreeSearchSpace CreateSearchSpace(IReadOnlyList<string> variables)
    {
        return new(20, 10, [.. Symbols.MinimalOperations, Symbols.Variable(variables), Symbols.Parameter()]);
    }

    // The new occurrence of k uses the number the expression already has. Only a new name draws a start.
    [Theory]
    [InlineData(0.0, "(4 + 4)")]
    [InlineData(0.5, "(4 + 7.5)")]
    public void Mutate_ReusesTheValueOfASharedNumberOrDrawsItOnce(double symbolDraw, string expected)
    {
        var start = new UniformDoubleDistribution(0.0, 10.0);
        var searchSpace = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, Symbols.Parameter("k", start), Symbols.Parameter("m", start)]);
        var parent = (Parameter("k", 4.0) + Constant(1.0)).Build([.. searchSpace.Symbols, Symbols.Constant(1.0)]);
        var random = new SequenceRandomNumberGenerator(0.9, symbolDraw, 0.75); // Select the constant, the new symbol and a start.

        var offspring = NodeReplacementMutator.Mutate(parent, random, searchSpace);

        offspring.ToInfixString().ShouldBe(expected);
        searchSpace.Contains(offspring).ShouldBeTrue();
    }
}
