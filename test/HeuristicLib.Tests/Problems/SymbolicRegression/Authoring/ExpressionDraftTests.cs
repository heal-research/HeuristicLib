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

    // length: at most 5, depth: at most 3, where x + x * x has 5 and 3
    [Fact]
    public void Build_RejectsAFormulaThatTheSearchSpaceDoesNotContain()
    {
        var inputs = new DataSchema([new("x"), new("count", DType.Int32), new("isHot", DType.Boolean)]);
        var space = new ExpressionTreeSearchSpace(
            5, 3, [Symbols.Addition, Symbols.Multiplication, Symbols.Negation, Symbols.Variable(["x", "count", "isHot"])], inputs).ForResult(new ExpressionType());
        var (x, isHot) = (Variable("x"), Variable("isHot"));

        ShouldBuild(x + x * x);
        ShouldBuild(Variable("count"));
        ShouldReject(Negate(x + x * x), "6 nodes", "at most 5");
        ShouldReject(Negate(Negate(Negate(x))), "depth of 4", "at most 3");
        ShouldReject(x + Negate(isHot), "'negate'", "Boolean");
        ShouldReject(isHot, "Boolean", "Float64");
        ShouldReject(Sin(x), "sin");

        void ShouldBuild(ExpressionDraft draft)
        {
            draft.TryBuild(space, out var expression).ShouldBeTrue();
            space.Contains(expression).ShouldBeTrue();
            draft.Build(space).ShouldBe(expression);
        }

        void ShouldReject(ExpressionDraft draft, params string[] reasons)
        {
            draft.TryBuild(space, out var expression).ShouldBeFalse();
            expression.ShouldBeNull();
            var message = Should.Throw<InvalidOperationException>(() => draft.Build(space)).Message;
            foreach (var reason in reasons)
                message.ShouldContain(reason);
        }
    }

    [Fact]
    public void Build_RejectsAFormulaThatHasToCalculateTooMuch()
    {
        var twice = Symbols.Define("twice", x => x + x);
        var space = new ExpressionTreeSearchSpace(40, 40, [twice, new VariableSymbol(["x"])]);

        Nest(5).TryBuild(space, out _).ShouldBeTrue();
        Nest(30).TryBuild(space, out _).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => Nest(30).Build(space)).Message.ShouldContain("instructions");

        ExpressionDraft Nest(int count) => Enumerable.Range(0, count).Aggregate(Variable("x"), (draft, _) => twice.Call(draft));
    }

    [Fact]
    public void Build_AcceptsEveryRandomStartOfADeclaredParameter()
    {
        var symbol = Symbols.Parameter(new UniformDoubleDistribution(-1.0, 2.0), minimum: 0.0, maximum: 1.0);
        var space = new ExpressionTreeSearchSpace(3, 2, [Symbols.Addition, symbol]);
        var random = RandomNumberGenerator.Create(1);

        for (var i = 0; i < 100; i++)
            (Parameter(symbol) + Parameter(symbol)).TryBuild(space, out _, random).ShouldBeTrue();
    }

    [Fact]
    public void BuildWithSymbols_HasNoLimits()
    {
        var sum = Enumerable.Repeat(Variable("x"), 100).Aggregate((left, right) => left + right);

        sum.TryBuild([Symbols.Addition, new VariableSymbol(["x"])], out var expression).ShouldBeTrue();
        expression.Length.ShouldBe(199);
    }

    [Fact]
    public void AVeryDeepDraft_IsRejectedInsteadOfEndingTheProcess()
    {
        var sum = Enumerable.Repeat<ExpressionDraft>(Variable("x"), 100_000).Aggregate((left, right) => left + right);

        sum.TryBuild([Symbols.Addition, new VariableSymbol(["x"])], out _).ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => sum.Build()).Message.ShouldContain("nested too deeply");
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
    public void Build_AcceptsUsesOfANameThatAreWrittenTheSameWay()
    {
        (Parameter("k", 1.0, minimum: 0.0) * Variable("x") + Parameter("k", 1.0, minimum: 0.0)).Build().GetParameters().Count.ShouldBe(1);
        var draft = Parameter(Symbols.Parameter("k", 1.0)) * Variable("x") + Parameter(Symbols.Parameter("k", 1.0));
        draft.Build().GetParameters().Count.ShouldBe(1);
    }

    [Fact]
    public void Build_RejectsUsesOfANameThatAreWrittenDifferently()
    {
        var symbol = Symbols.Parameter("k", 1.0);
        (ExpressionDraft First, ExpressionDraft Second, string Difference)[] conflicts =
        [
            (Parameter("k", 1.0), Parameter("k", 1), "type"),
            (Parameter("k", 1.0), Parameter("k", 1.0, minimum: 0.0), "bounds"),
            (Parameter("k", 1.0, minimum: 0.0), Parameter("k", 1.0, minimum: 0.5), "bounds"),
            (Parameter("k", 1.0), Parameter("k", 2.0), "start"),
            (Parameter("k", 0.0), Parameter("k", -0.0), "start"),
            (Parameter(symbol), Parameter(symbol, 1.0), "start"),
            (Parameter(symbol), Parameter("k", 1.0), "declaration"),
            (Parameter(symbol), Parameter(Symbols.Parameter("k", 1.0, perturbation: new ResampleInitialNumericPerturbation())), "mutation")
        ];

        foreach (var (first, second, difference) in conflicts)
        {
            foreach (var draft in new[] { first + second, second + first })
            {
                var message = Should.Throw<InvalidOperationException>(() => draft.Build()).Message;
                message.ShouldContain("'k'");
                message.ShouldContain(difference);
                message.ShouldEndWith("Write it in the same way at every use. In C#, write it once and reuse the variable.");
            }
        }
    }

    // The search space declares the bounds that one use leaves out, which does not make the uses alike.
    [Fact]
    public void Build_RejectsUsesOfANameThatDifferEvenIfTheSearchSpaceHasOneMatch()
    {
        var space = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, Symbols.Parameter("k", 1.0, minimum: 0.0)]);

        (Parameter("k", 1.0) + Parameter("k", 1.0)).TryBuild(space, out _).ShouldBeTrue();
        (Parameter("k", 1.0, minimum: 0.0) + Parameter("k", 1.0, minimum: 0.0)).TryBuild(space, out _).ShouldBeTrue();
        (Parameter("k", 1.0) + Parameter("k", 1.0, minimum: 0.0)).TryBuild(space, out _).ShouldBeFalse();
        (Parameter("k", 1.0, minimum: 0.0) + Parameter("k", 1.0)).TryBuild(space, out _).ShouldBeFalse();
    }

    [Fact]
    public void Build_StartsADeclaredParameterAsTheDraftOrTheDeclarationSays()
    {
        var symbol = Symbols.Parameter("k", 1.0, maximum: 5.0);

        Parameter(symbol).Build().GetParameter<double>("k").Value.ShouldBe(1.0);
        (Parameter(symbol, 4.0) + Parameter(symbol, 4.0)).Build().GetParameters<double>().GetValues().ShouldBe([4.0]);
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

    // A mistake of a rule or of the configuration is no formula that fails to fit.
    [Fact]
    public void TryBuild_LetsTheMistakesOfOthersThrough()
    {
        var space = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, Symbols.Variable(["x"])]);
        var model = new Nonterminal("model");
        var wrong = space with { Grammar = new ExpressionGrammar(model, [model.Produces(Variable("y"))]) };

        Should.Throw<InvalidOperationException>(() => Variable("x").TryBuild(space with { Rules = [new WrongRule()] }, out _)).Message.ShouldBe(WrongRule.Mistake);
        Should.Throw<InvalidOperationException>(() => Variable("x").TryBuild(wrong, out _)).Message.ShouldContain("'y'");
        Variable("z").TryBuild(wrong, out _).ShouldBeFalse("the formula has an unknown variable, so nobody needs the grammar");
    }

    internal sealed record WrongRule : ExpressionRule
    {
        internal const string Mistake = "bug in my rule";

        public override string Description => "always fails";

        public override bool IsSatisfiedBy(ExpressionTree tree) => throw new InvalidOperationException(Mistake);
    }
}
