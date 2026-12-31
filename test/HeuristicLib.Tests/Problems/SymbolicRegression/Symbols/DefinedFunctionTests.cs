using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Checks functions that <c>Symbols.Define</c> composes from other symbols.</summary>
public sealed class DefinedFunctionTests
{
    private static readonly ExpressionDraft X = Variable("x");

    // slope * x + slope: the two uses of the name share one number.
    private static readonly FunctionSymbol Scaled = Symbols.Define("scaled", x => Parameter("slope", 2.0) * x + Parameter("slope", 2.0));

    [Fact]
    public void Define_KeepsTheFunctionAsOneNodeAndEvaluatesItsFormula()
    {
        var difference = Symbols.Define("difference", (a, b) => a - b);
        var weightedSum = Symbols.Define("weightedSum", 4, inputs => inputs[0] * inputs[1] + inputs[2] * inputs[3]);

        var expression = difference.Call(X, Variable("y")).Build();

        expression.Length.ShouldBe(3);
        expression.ToInfixString().ShouldBe("difference(x, y)");
        expression.EvaluateRow(("x", 5.0), ("y", 2.0)).ShouldBe(3.0);
        weightedSum.Call(X, Constant(2.0), X, Constant(3.0)).Build().EvaluateRow(("x", 5.0)).ShouldBe(25.0);
    }

    [Fact]
    public void Gaussian_IsTheBellCurveAUserWouldDefine()
    {
        var gaussian = Symbols.Define("gaussian", x => Exp(Negate(Square(x))));
        var expression = Symbols.Gaussian.Call(X).Build();

        Symbols.Gaussian.ShouldBe(gaussian);
        expression.Length.ShouldBe(2);
        expression.EvaluateRow(("x", 0.0)).ShouldBe(1.0);
        expression.EvaluateRow(("x", -2.0)).ShouldBe(Math.Exp(-4.0), 1e-15);
        ExpressionMetrics.Complexity.Evaluate(expression).ShouldBe(3.0); // 1 + 2 for the variable, as for any defined function
        Symbols.ExtendedOperations.ShouldNotContain(Symbols.Gaussian);
    }

    [Fact]
    public void Gaussian_IsParsedOnlyWithASearchSpaceThatContainsIt()
    {
        var space = new ExpressionTreeSearchSpace(5, 3, [Symbols.Gaussian, Symbols.Variable(["x"])]);
        var expression = Symbols.Gaussian.Call(X).Build(space);

        expression.ToInfixString().ShouldBe("gaussian(x)");
        InfixExpressionParser.Parse("gaussian(x)", space).ShouldBe(expression);
        InfixExpressionParser.TryParse("gaussian(x)", out _).ShouldBeFalse();
    }

    // Both functions show their name bare or in backticks, although their formulas are the same.
    [Fact]
    public void AUserFunctionNamedSigmoid_DiffersFromTheLibraryOne()
    {
        var own = Symbols.Define("sigmoid", x => Constant(1.0) / (Constant(1.0) + Exp(Negate(x))));
        var space = new ExpressionTreeSearchSpace(5, 3, [Symbols.Sigmoid, own, Symbols.Variable(["x"])]);

        own.ShouldNotBe(Symbols.Sigmoid);
        Sigmoid(X).Build(space).ToInfixString().ShouldBe("sigmoid(x)");
        InfixExpressionParser.Parse("Sigmoid(x)", space).Root.Symbol.ShouldBe(Symbols.Sigmoid);
        InfixExpressionParser.Parse("`sigmoid`(x)", space).Root.Symbol.ShouldBe(own);
        ExpressionMetrics.Complexity.Evaluate(Sigmoid(X).Build()).ShouldBe(4.0); // 2^2
        ExpressionMetrics.Complexity.Evaluate(own.Call(X).Build()).ShouldBe(3.0); // 1 + 2
    }

    [Fact]
    public void Define_RunsTheDefinitionOnce()
    {
        var runs = 0;
        var function = Symbols.Define("twice", x =>
        {
            runs++;
            return x + x;
        });

        (function.Call(X) + function.Call(X)).Build().EvaluateRow(("x", 1.0)).ShouldBe(4.0);

        runs.ShouldBe(1);
    }

    [Fact]
    public void LocalNames_AreSharedWithinAnOccurrenceAndIndependentBetweenOccurrences()
    {
        var expression = (Scaled.Call(X) + Scaled.Call(X)).Build();

        var edited = expression.WithParameterValues([3.0, 10.0]);

        expression.GetParameters().Select(parameter => parameter.Name).ShouldBe(["slope", "slope"]);
        expression.EvaluateRow(("x", 1.0)).ShouldBe(8.0); // 2 (2 + 2)
        edited.EvaluateRow(("x", 1.0)).ShouldBe(26.0); // (3 + 3) + (10 + 10)
        edited.ShouldNotBe(expression);
    }

    [Fact]
    public void ANameOutsideTheFunction_IsAnotherParameter()
    {
        var expression = (Parameter("slope", 5.0) * Scaled.Call(X)).Build();

        var edited = expression.WithParameter("slope", 7.0);

        expression.GetParameters<double>().GetValues().ShouldBe([5.0, 2.0]);
        edited.GetParameters<double>().GetValues().ShouldBe([7.0, 2.0]);
    }

    [Fact]
    public void ASharedArgument_StaysOneNumberAcrossCalls()
    {
        var product = Symbols.Define("product", (x, factor) => x * factor);
        var factor = Parameter("factor", 2.0);
        var expression = (product.Call(X, factor) + product.Call(Variable("y"), factor)).Build();

        var edited = expression.WithParameter("factor", 3.0);

        expression.GetParameters().Count.ShouldBe(1);
        edited.EvaluateRow(("x", 4.0), ("y", 5.0)).ShouldBe(27.0);
    }

    [Fact]
    public void NestedFunctions_GetTheirOwnNumbersAtEveryUse()
    {
        // scaled(x) - scaled(1) + slope, where the last slope belongs to the outer function.
        var outer = Symbols.Define("outer", x => Scaled.Call(x) - Scaled.Call(Constant(1.0)) + Parameter("slope", 100.0));
        var expression = outer.Call(X).Build();

        var edited = expression.WithParameterValues([3.0, 5.0, 7.0]);

        expression.GetParameters<double>().GetValues().ShouldBe([2.0, 2.0, 100.0]);
        expression.EvaluateRow(("x", 4.0)).ShouldBe(106.0); // (8 + 2) - (2 + 2) + 100
        edited.EvaluateRow(("x", 4.0)).ShouldBe(12.0); // (12 + 3) - (5 + 5) + 7
        // Only the name of the outer function is visible at the occurrence.
        edited.RootPoint.GetParameter<double>("slope").Value.ShouldBe(7.0);
        edited.WithParameter(edited.RootPoint, "slope", 0.0).GetParameters<double>().GetValues().ShouldBe([3.0, 5.0, 0.0]);
    }

    [Fact]
    public void ARepeatedName_MeansTheOuterParameterAfterANestedOneOfTheSameName()
    {
        var outer = Symbols.Define("outer", x => Scaled.Call(x) + Parameter("slope", 100.0) * x + Parameter("slope", 100.0));
        var expression = outer.Call(X).Build();

        expression.GetParameters<double>().GetValues().ShouldBe([2.0, 100.0]);
        expression.EvaluateRow(("x", 4.0)).ShouldBe(510.0); // (2 * 4 + 2) + (100 * 4 + 100)
    }

    [Fact]
    public void Edits_CarryTheNumbersOfAnOccurrence()
    {
        var donor = (Scaled.Call(X) + Constant(1.0)).Build().WithParameterValues([9.0]);
        var recipient = (X * Variable("y")).Build();

        var edited = recipient.RootPoint.Child(1).ReplaceWith(donor.RootPoint.Child(0));

        edited.GetParameters<double>().GetValues().ShouldBe([9.0]);
        donor.RootPoint.Child(0).ToExpression().GetParameters<double>().GetValues().ShouldBe([9.0]);
        edited.EvaluateRow(("x", 1.0), ("y", 0.0)).ShouldBe(18.0);
    }

    [Fact]
    public void Text_StatesTheNumbersOfAnOccurrenceAfterItsArguments()
    {
        var space = new ExpressionTreeSearchSpace(10, 5, [Symbols.Addition, Scaled, Symbols.Variable(["x"])]);
        var expression = (Scaled.Call(X) + Scaled.Call(X)).Build(space).WithParameterValues([3.0, 10.0]);

        var text = expression.ToInfixString(InfixConstantNotation.MarkAll);

        text.ShouldBe("(scaled(x, param(slope, 3)) + scaled(x, param(slope, 10)))");
        InfixExpressionParser.Parse(text, space).ShouldBe(expression);
        InfixExpressionParser.Parse(expression.ToInfixString(), space).ShouldBe(expression);
        InfixExpressionParser.Parse("scaled(x)", space).GetParameters<double>().GetValues().ShouldBe([2.0]);
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("scaled(x, param(width, 3))", space));
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("scaled(x, x)", space));
    }

    // y = 3 x + 3 on x = 0, 1, 2.
    [Fact]
    public void Fitting_ChangesTheNumbersOfAnOccurrence()
    {
        var data = new RegressionData(new DataFrame([new Series<double>("x", [0.0, 1.0, 2.0])]), new Series<double>("target", [3.0, 6.0, 9.0]));
        var expression = Scaled.Call(X).Build();

        NumericParameterFitter.TryFit(expression, data, 100, out var fitted, TestContext.Current.CancellationToken).ShouldBeTrue();

        fitted.RootPoint.GetParameter<double>("slope").Value.ShouldBe(3.0, 1e-8);
        expression.RootPoint.GetParameter<double>("slope").Value.ShouldBe(2.0);
    }

    [Fact]
    public void AFunctionNamedLikeABuiltInOne_IsAnotherFunction()
    {
        var plus = Symbols.Define("+", (a, b) => a - b);
        var space = new ExpressionTreeSearchSpace(5, 3, [Symbols.Addition, plus, Symbols.Variable(["x", "y"])]);
        var expression = plus.Call(X, Variable("y")).Build(space);

        plus.ShouldNotBe(Symbols.Addition);
        expression.ShouldNotBe((X + Variable("y")).Build(space));
        expression.EvaluateRow(("x", 5.0), ("y", 2.0)).ShouldBe(3.0);
        expression.ToInfixString().ShouldBe("`+`(x, y)");
        InfixExpressionParser.Parse("`+`(x, y)", space).ShouldBe(expression);
        InfixExpressionParser.Parse("x + y", space).Root.Symbol.ShouldBe(Symbols.Addition);
    }

    [Fact]
    public void Functions_AreEqualIfTheirNamesAndFormulasAre()
    {
        Symbols.Define("scaled", x => Parameter("slope", 2.0) * x + Parameter("slope", 2.0)).ShouldBe(Scaled);
        Symbols.Define("other", x => Parameter("slope", 2.0) * x + Parameter("slope", 2.0)).ShouldNotBe(Scaled);
        Symbols.Define("scaled", x => Parameter("slope", 3.0) * x + Parameter("slope", 3.0)).ShouldNotBe(Scaled);
        Symbols.Define("scaled", x => Parameter(2.0) * x + Parameter(2.0)).ShouldNotBe(Scaled);
        Symbols.Define("scaled", x => Parameter("slope", 2.0, minimum: 0.0) * x + Parameter("slope", 2.0, minimum: 0.0))
            .ShouldNotBe(Scaled);
    }

    [Fact]
    public void Define_RejectsAFormulaThatIsNotSelfContained()
    {
        ExpressionDraft? foreignArgument = null;
        Symbols.Define("first", x => foreignArgument = x);

        Should.Throw<ArgumentException>(() => Symbols.Define("reads", x => x + Variable("y"))).Message.ShouldContain("'y'");
        Should.Throw<ArgumentException>(() => Symbols.Define("borrows", x => x + foreignArgument!)).Message.ShouldContain("another definition");
        Should.Throw<ArgumentException>(() => Symbols.Define("conflicts", x => x * Parameter("k", 1.0) + Parameter("k", 2.0))).Message.ShouldContain("'k'");
        Should.Throw<ArgumentException>(() => Symbols.Define("conflicts", x => x * Parameter("k", 1.0) + Parameter("k", 1.0, minimum: 0.0)))
            .Message.ShouldContain("bounds");
        Should.Throw<InvalidOperationException>(() => (foreignArgument! + Constant(1.0)).Build());
    }

    [Fact]
    public void Define_RejectsAnEmptyNameAndAMissingArgument()
    {
        Should.Throw<ArgumentException>(() => Symbols.Define(" ", x => x));
        Should.Throw<ArgumentOutOfRangeException>(() => Symbols.Define("constant", 0, _ => Constant(1.0)));
        Should.Throw<ArgumentException>(() => Scaled.Call(X, X));
    }

    [Fact]
    public void ARandomStartInTheFormula_IsDrawnPerOccurrence()
    {
        var noisy = Symbols.Define("noisy", x => x + Parameter(Symbols.Parameter(new UniformDoubleDistribution(0.0, 10.0))));
        var draft = noisy.Call(X) + noisy.Call(X);

        var expression = draft.Build(new SequenceRandomNumberGenerator(0.25, 0.75));

        expression.GetParameters<double>().GetValues().ShouldBe([2.5, 7.5]);
        Should.Throw<InvalidOperationException>(() => draft.Build()).Message.ShouldContain("random");
    }

    [Fact]
    public void AFormulaThatCalculatesWithABoolean_FailsWhenItIsCompiled()
    {
        var flagged = Symbols.Define("flagged", x => x + Constant(true));
        var expression = flagged.Call(X).Build();

        expression.ToInfixString().ShouldBe("flagged(x)");
        Should.Throw<InvalidOperationException>(() => expression.Compile()).Message.ShouldContain("Boolean");
    }

    [Fact]
    public void Define_RejectsAVariableInEveryWayToWriteOne()
    {
        Should.Throw<ArgumentException>(() => Symbols.Define("f", x => x + Apply(new VariableSymbol(["y"]), "y"))).Message.ShouldContain("'y'");
    }

    [Theory]
    [InlineData("sin", "`sin`(x)")]
    [InlineData("Sin", "`Sin`(x)")]
    [InlineData("aq", "`aq`(x)")]
    [InlineData("sigmoid", "`sigmoid`(x)")]
    [InlineData("Mean", "`Mean`(x)")]
    [InlineData("floor", "`floor`(x)")]
    [InlineData("reciprocal", "`reciprocal`(x)")]
    [InlineData("gaussian", "gaussian(x)")]
    [InlineData("other", "other(x)")]
    public void AFunctionNamedLikeABuiltInOne_IsQuotedInText(string name, string text)
    {
        var function = Symbols.Define(name, x => x + x);
        var space = new ExpressionTreeSearchSpace(5, 3, [Symbols.Sine, function, Symbols.Variable(["x"])]);
        var expression = function.Call(X).Build(space);

        expression.ToInfixString().ShouldBe(text);
        InfixExpressionParser.Parse(text, space).ShouldBe(expression);
        InfixExpressionParser.Parse("sin(x)", space).Root.Symbol.ShouldBe(Symbols.Sine);
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse("`cos`(x)"));
    }

    // Without a marker, a value may leave out its name and type.
    [Theory]
    [InlineData("f(x, param(slope, 3), param(count, int(4)), param(5))", true)]
    [InlineData("f(x, 3, 4, 5)", true)]
    [InlineData("f(x, 3, int(4), 5)", true)]
    [InlineData("f(x, param(slope, int(3)), 4, 5)", false)]
    [InlineData("f(x, int(3), 4, 5)", false)]
    [InlineData("f(x, 3, param(count, 4), 5)", false)]
    [InlineData("f(x, param(3), 4, 5)", false)]
    [InlineData("f(x, param(count, 3), 4, 5)", false)]
    [InlineData("f(x, 3, 4, param(slope, 5))", false)]
    public void Text_OfAMarkedValueStatesItsNameAndType(string text, bool isValid)
    {
        var function = Symbols.Define("f", x => Parameter("slope", 1.0) * x + Parameter("count", 2) + Parameter(0.0));
        var space = new ExpressionTreeSearchSpace(5, 3, [function, Symbols.Variable(["x"])]);

        if (isValid)
            InfixExpressionParser.Parse(text, space).GetParameters().Select(parameter => parameter.ToString()).ShouldBe(["slope = 3", "count = 4", "parameter = 5"]);
        else
            Should.Throw<FormatException>(() => InfixExpressionParser.Parse(text, space)).Message.ShouldNotContain("''");
    }
}
