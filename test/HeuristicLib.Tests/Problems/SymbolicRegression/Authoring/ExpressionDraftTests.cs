using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Authoring;

public sealed class ExpressionDraftTests
{
    [Fact]
    public void Build_CreatesNodesWithLocalSymbols()
    {
        var expression = (Variable("x0") + Constant(2.0) * Parameter(3.0)).Build();

        expression.ToInfixString().ShouldBe("(x0 + (2 * 3))");
        expression.TraversePostOrder().Select(node => node.Symbol).ShouldBe([
            new VariableSymbol(["x0"]),
            Symbols.Constant(2.0),
            Symbols.Parameter(),
            Symbols.Multiplication,
            Symbols.Addition
        ]);
    }

    [Fact]
    public void Build_ResolvesSymbolsFromSearchSpace()
    {
        var variable = new VariableSymbol(["x0", "x1"]);
        var constant = Symbols.Parameter(new UniformDoubleDistribution(10, 20), perturbation: new ResampleInitialNumericPerturbation());
        var searchSpace = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, variable, constant]);

        var expression = (Variable("x0", variable) + Parameter(constant, 12.0)).Build(searchSpace);
        var root = expression.Root;

        root.Symbol.ShouldBe(Symbols.Addition);
        root.GetChild(0).Symbol.ShouldBe(variable);
        root.GetChild(1).Symbol.ShouldBe(constant);
    }

    [Fact]
    public void TryBuild_ReturnsFalseForAmbiguousSymbol()
    {
        var searchSpace = new ExpressionTreeSearchSpace(1, 1, [new VariableSymbol(["x0"]), new VariableSymbol(["x0"])]);

        Variable("x0").TryBuild(searchSpace, out _).ShouldBeFalse();
    }

    [Fact]
    public void Variable_RejectsANameNotAllowedByItsExplicitSymbol()
    {
        var symbol = new VariableSymbol(["x0"]);

        Should.Throw<ArgumentException>(() => Variable("x1", symbol));
    }

    [Fact]
    public void Build_PreservesRepeatedVariableOccurrences()
    {
        var expression = (Variable("x0") + Variable("x0")).Build();

        expression.TraversePostOrder()
            .OfType<ExpressionNode<string>>()
            .Select(node => node.Value)
            .ShouldBe(["x0", "x0"]);
    }

    [Fact]
    public void Build_PreservesFixedAndEvolvableConstantMetadata()
    {
        var expression = (Constant(1.0) + Parameter(2.0)).Build();
        var root = expression.Root;

        root.GetChild(0).Symbol.ShouldBe(Symbols.Constant(1.0));
        root.GetChild(1).Symbol.ShouldBe(Symbols.Parameter());
    }

    [Fact]
    public void ToInfixString_FormatsBinaryExpression()
    {
        (Variable("x0") + Constant(2.0) * Variable("x1")).Build().ToInfixString().ShouldBe("(x0 + (2 * x1))");
    }

    [Fact]
    public void Operators_MapToExpectedOperations()
    {
        (Variable("left") - Variable("right")).Build().ToInfixString().ShouldBe("(left - right)");
        (Variable("left") / Variable("right")).Build().ToInfixString().ShouldBe("(left / right)");
    }

    [Fact]
    public void Apply_RejectsAnIncorrectNumberOfChildren()
    {
        Should.Throw<ArgumentException>(() => Apply(Symbols.Addition, Variable("x0")));
    }

    [Fact]
    public void Build_AcceptsUsesOfANameThatLeaveTheDeclarationOpen()
    {
        var expression = (Parameter("k", 1.0) * Variable("x") + Parameter("k", 1.0, minimum: 0.0, maximum: 2.0)).Build();

        var parameter = expression.GetParameters<double>().ShouldHaveSingleItem();
        parameter.Minimum.ShouldBe(0.0);
        parameter.Maximum.ShouldBe(2.0);
    }

    [Fact]
    public void Build_RejectsConflictingUsesOfAName()
    {
        ExpressionDraft[] conflicts =
        [
            Parameter("k", 1.0) + Parameter("k", 2.0),
            Parameter("k", 1.0) + Parameter("k", 1),
            Parameter("k", 1.0, minimum: 0.0) + Parameter("k", 1.0, minimum: 0.5),
            Parameter(Symbols.Parameter("k", 1.0, maximum: 5.0)) + Parameter("k", 1.0, maximum: 4.0),
            Parameter("k", 9.0) + Parameter(Symbols.Parameter("k", 1.0, maximum: 5.0))
        ];

        foreach (var conflict in conflicts)
            Should.Throw<InvalidOperationException>(() => conflict.Build()).Message.ShouldContain("'k'");
    }

    [Fact]
    public void Build_StartsADeclaredParameterAsTheDraftOrTheDeclarationSays()
    {
        var symbol = Symbols.Parameter("k", 1.0, maximum: 5.0);

        Parameter(symbol).Build().GetParameter<double>("k").Value.ShouldBe(1.0);
        (Parameter(symbol) + Parameter("k", 4.0)).Build().GetParameters<double>().GetValues().ShouldBe([4.0]);
        Parameter(symbol, 2.0).Build().GetParameter<double>("k").Declaration.ShouldBeSameAs(symbol);
        Should.Throw<ArgumentException>(() => Parameter(symbol, 6.0)).Message.ShouldContain("'k'");
    }

    [Fact]
    public void Build_DrawsARandomStartOncePerSharedName()
    {
        var symbol = Symbols.Parameter("k", new UniformDoubleDistribution(0.0, 10.0));
        var draft = Parameter(symbol) * Variable("x") + Parameter(symbol);

        var expression = draft.Build(new SequenceRandomNumberGenerator(0.25));

        expression.GetParameters<double>().GetValues().ShouldBe([2.5]);
        Should.Throw<InvalidOperationException>(() => draft.Build()).Message.ShouldContain("random");
    }

    [Fact]
    public void Build_TakesTheDeclarationOfAParameterFromTheSearchSpace()
    {
        var shared = Symbols.Parameter("k", 1.0, minimum: 0.0, maximum: 5.0);
        var bounded = Symbols.Parameter(0.5, minimum: 0.0, maximum: 1.0);
        var free = Symbols.Parameter();
        var space = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, Symbols.Variable(["x"]), shared, bounded, free]);

        var expression = (Parameter("k", 3.0) + Parameter(0.25, minimum: 0.0, maximum: 1.0)).Build(space);

        expression.GetParameters<double>().Select(parameter => parameter.Declaration).ShouldBe([shared, bounded]);
        space.Contains(expression).ShouldBeTrue();
        // Two unnamed declarations would match, and the draft does not say which one it wants.
        Parameter(0.25).TryBuild(space, out _).ShouldBeFalse();
        Parameter(free, 0.25).TryBuild(space, out _).ShouldBeTrue();
        Parameter("k", 9.0).TryBuild(space, out _).ShouldBeFalse();
        Parameter("other", 1.0).TryBuild(space, out _).ShouldBeFalse();
        Parameter("k", 3).TryBuild(space, out _).ShouldBeFalse();
    }

    [Fact]
    public void Parameter_RejectsAStartOutsideItsBounds()
    {
        Should.Throw<ArgumentException>(() => Parameter(2.0, maximum: 1.0));
        Should.Throw<ArgumentException>(() => Parameter("k", double.PositiveInfinity));
        Should.Throw<ArgumentException>(() => Parameter(0, minimum: 1));
    }
}
