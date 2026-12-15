using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.Encodings.SymbolicExpressions.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators.SymbolicExpressionMutators;

public sealed class NodeReplacementMutatorTests
{
    [Theory]
    [InlineData(1, -2.0)]
    [InlineData(2, -1.0)]
    [InlineData(3, 4.0)]
    public void MutateCandidate_ReplacesAnOperationAndKeepsItsChildrenInOrder(int arity, double expectedValue)
    {
        (OperationSymbol Original, OperationSymbol Replacement) symbols = arity switch
        {
            1 => (Symbols.SquareRoot, Symbols.Negation),
            2 => (Symbols.Addition, Symbols.Subtraction),
            3 => (new ThreeTermSymbol(SubtractSecond: false), new ThreeTermSymbol(SubtractSecond: true)),
            _ => throw new ArgumentOutOfRangeException(nameof(arity))
        };
        var variables = new VariableSymbol(["x0", "x1", "x2"]);
        var space = new ExpressionTreeSearchSpace(4, 2, [variables, symbols.Replacement, symbols.Original]);
        var children = Enumerable.Range(0, arity)
            .Select(index => (ExpressionNode)new VariableExpressionNode(variables, $"x{index}"))
            .ToImmutableArray();
        var parent = new ExpressionTree(symbols.Original.CreateNode(new SequenceRandomNumberGenerator(), children));

        var offspring = new NodeReplacementMutator().MutateCandidate(parent,
            new SequenceRandomNumberGenerator(0.0, 0.0), space);

        offspring.Root.Symbol.ShouldBe(symbols.Replacement);
        offspring.Root.Arity.ShouldBe(arity);
        for (var i = 0; i < children.Length; i++)
            offspring.Root.GetChild(i).ShouldBeSameAs(children[i]);
        offspring.EvaluateSingleRow(("x0", 2.0), ("x1", 3.0), ("x2", 5.0)).ShouldBe(expectedValue);
        space.Contains(offspring).ShouldBeTrue();
        parent.Root.Symbol.ShouldBe(symbols.Original);
    }

    [Theory]
    [InlineData(false, 0.75, 13.0)]
    [InlineData(true, 0.5, 12.0)]
    public void MutateCandidate_SamplesTheReplacementTerminalInitializer(
        bool replaceFixedConstant, double draw, double expectedValue)
    {
        var replacement = new EvolvableConstantSymbol(new UniformDoubleDistribution(10.0, 14.0), new ResampleInitialNumericPerturbation());
        var space = new ExpressionTreeSearchSpace(1, 1, [replacement]);
        var parent = replaceFixedConstant ? FixedConstant(1.0).Build() : Variable("x0").Build();

        var offspring = new NodeReplacementMutator().MutateCandidate(parent,
            new SequenceRandomNumberGenerator(0.0, draw), space);

        offspring.Root.Symbol.ShouldBe(replacement);
        offspring.EvaluateSingleRow().ShouldBe(expectedValue);
        space.Contains(offspring).ShouldBeTrue();
    }

    [Fact]
    public void MutateCandidate_ReplacesOnlyTheSelectedNestedOperation()
    {
        var space = new ExpressionTreeSearchSpace(5, 3, [Symbols.Subtraction, Symbols.Addition, Symbols.Multiplication],
            ["x0", "x1", "x2"], constants: []);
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
        offspring.EvaluateSingleRow(("x0", 2.0), ("x1", 3.0), ("x2", 5.0)).ShouldBe(0.0);
        space.Contains(offspring).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_ReplacesVariableWithAnAllowedVariable()
    {
        var searchSpace = CreateSearchSpace(["x0", "x1"]);
        var mutant = NodeReplacementMutation.Mutate(Variable("x0").Build(), new SequenceRandomNumberGenerator(0.0, 0.0, 0.9), searchSpace);

        mutant.ToInfixString().ShouldBe("x1");
        searchSpace.Contains(mutant).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_PreservesAggregateContainmentForANonCanonicalVariableOrigin()
    {
        var origin = new VariableSymbol(["x0", "x1"]);
        var parent = new ExpressionTree(new VariableExpressionNode(origin, "x0"));
        var searchSpace = new ExpressionTreeSearchSpace(1, 1,
        [
            new VariableSymbol(["x0"]),
            new VariableSymbol(["x1"])
        ]);

        var offspring = NodeReplacementMutation.Mutate(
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
        var mutant = NodeReplacementMutation.Mutate(parent, new SequenceRandomNumberGenerator(0.0, 0.0, 0.0), searchSpace);

        mutant.ToInfixString().ShouldBe("x0");
        searchSpace.Contains(mutant).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_ReplacesFixedConstantsWithAllowedVariables()
    {
        var variableOnly = new ExpressionTreeSearchSpace(1, 1, [new VariableSymbol(["x0"])]);

        var variable = NodeReplacementMutation.Mutate(FixedConstant(100.0).Build(), new SequenceRandomNumberGenerator(0.0, 0.0), variableOnly);

        variable.ToInfixString().ShouldBe("x0");
        variableOnly.Contains(variable).ShouldBeTrue();
    }

    [Fact]
    public void Mutate_UsesVariableTerminalsWhenOnlyVariablesAreAvailable()
    {
        var variables = new ExpressionTreeSearchSpace(1, 1, [new VariableSymbol(["x0", "x1"])]);

        var result = NodeReplacementMutation.Mutate(Variable("x0").Build(), new SequenceRandomNumberGenerator(0.0, 0.9), variables);

        result.ToInfixString().ShouldBe("x1");
        variables.Contains(result).ShouldBeTrue();
    }

    private static ExpressionTreeSearchSpace CreateSearchSpace(IReadOnlyList<string> variables)
    {
        return new(20, 10, Symbols.MinimalOperations, variables);
    }

    private sealed record ThreeTermSymbol(bool SubtractSecond)
        : OperationSymbol(SubtractSecond ? "subtractSecond" : "sumThree", 3)
    {
        public override void Emit(ExpressionNode node, IExpressionEmitter emitter)
        {
            emitter.EmitChild(0);
            emitter.EmitChild(1);
            emitter.EmitOperation(SubtractSecond ? Operation.Subtract : Operation.Add);
            emitter.EmitChild(2);
            emitter.EmitOperation(Operation.Add);
        }
    }
}
