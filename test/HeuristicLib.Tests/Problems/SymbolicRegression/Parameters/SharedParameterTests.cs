using System.Globalization;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Parameters;

/// <summary>
/// Checks which numbers of an expression belong together, and which value wins when parts of two expressions meet.
/// </summary>
public sealed class SharedParameterTests
{
    private static readonly ExpressionDraft X = Variable("x");
    private static readonly ExpressionDraft Y = Variable("y");

    // a * x + a * y + offset + offset + 2 with a = 1 and both offsets 0. The values are a, the left offset and the right one.
    private static ExpressionTree CreateThreeCoordinateExpression()
    {
        var a = Parameter("a", 1.0);
        var offset = Parameter(0.0);
        return (a * X + a * Y + offset + offset + Constant(2.0)).Build();
    }

    [Fact]
    public void ThreeCoordinateExample_CountsASharedNumberOnceAndEveryIndependentOne()
    {
        var expression = CreateThreeCoordinateExpression();

        var edited = expression.WithParameterValues([3.0, 10.0, 100.0]);

        expression.GetParameters().Select(parameter => parameter.Name).ShouldBe(["a", null, null]);
        expression.GetParameters<double>().GetValues().ShouldBe([1.0, 0.0, 0.0]);
        expression.EvaluateRow(("x", 4.0), ("y", 5.0)).ShouldBe(11.0); // 4 + 5 + 2
        edited.EvaluateRow(("x", 4.0), ("y", 5.0)).ShouldBe(139.0); // 3 * 4 + 3 * 5 + 10 + 100 + 2
    }

    [Fact]
    public void ThreeCoordinateExample_SurvivesText()
    {
        var expression = CreateThreeCoordinateExpression().WithParameterValues([3.0, 10.0, 100.0]);

        var formatted = expression.ToInfixString(InfixConstantNotation.MarkAll);
        var parsed = InfixExpressionParser.Parse(formatted);

        formatted.ShouldBe("(((((param(a, 3) * x) + (param(a, 3) * y)) + param(10)) + param(100)) + fixed(2))");
        parsed.ShouldBe(expression);
        parsed.GetParameters<double>().GetValues().ShouldBe([3.0, 10.0, 100.0]);
    }

    [Fact]
    public void ThreeCoordinateExample_SurvivesExtraction()
    {
        var expression = CreateThreeCoordinateExpression().WithParameterValues([3.0, 10.0, 100.0]);

        var scaled = expression.RootPoint.Child(0).Child(0).Child(0).ToExpression(); // a * x + a * y

        scaled.GetParameters().Select(parameter => parameter.Name).ShouldBe(["a"]);
        scaled.WithParameter("a", 7.0).EvaluateRow(("x", 1.0), ("y", 2.0)).ShouldBe(21.0);
        expression.GetParameter<double>("a").Value.ShouldBe(3.0);
    }

    [Fact]
    public void ThreeCoordinateExample_SurvivesReplacement()
    {
        var expression = CreateThreeCoordinateExpression().WithParameterValues([3.0, 10.0, 100.0]);
        var firstOffset = expression.RootPoint.Child(0).Child(0).Child(1);

        var edited = firstOffset.ReplaceWith(X.Build());

        edited.GetParameters().Select(parameter => parameter.Name).ShouldBe(["a", null]);
        edited.GetParameters<double>().GetValues().ShouldBe([3.0, 100.0]);
        edited.WithParameter("a", 1.0).EvaluateRow(("x", 4.0), ("y", 5.0)).ShouldBe(115.0); // 4 + 5 + 4 + 100 + 2
    }

    // The target is 2 (x + y) - 3, so a is 2 and both offsets together make up for the fixed 2.
    [Fact]
    public void ThreeCoordinateExample_SurvivesFitting()
    {
        var data = new RegressionData(
            new DataFrame([new Series<double>("x", [0.0, 1.0, 2.0, 5.0]), new Series<double>("y", [1.0, 3.0, 0.0, 2.0])]),
            new Series<double>("target", [-1.0, 5.0, 1.0, 11.0]));
        var expression = CreateThreeCoordinateExpression();

        NumericParameterFitter.TryFit(expression, data, 100, out var fitted, TestContext.Current.CancellationToken).ShouldBeTrue();

        fitted.GetParameters().Select(parameter => parameter.Name).ShouldBe(["a", null, null]);
        var values = fitted.GetParameters<double>().GetValues();
        values[0].ShouldBe(2.0, 1e-6);
        (values[1] + values[2]).ShouldBe(-5.0, 1e-6);
        expression.ShouldBe(CreateThreeCoordinateExpression());
    }

    [Fact]
    public void Draft_UsedTwice_GivesIndependentNumbersUnlessItHasAName()
    {
        var independent = Parameter(1.0);
        var shared = Parameter("k", 1.0);

        (independent * X + independent * Y).Build().GetParameters().Count.ShouldBe(2);
        (shared * X + shared * Y).Build().GetParameters().Count.ShouldBe(1);
        (Parameter("k", 1.0) * X + Parameter("k", 1.0) * Y).Build().ShouldBe((shared * X + shared * Y).Build());
    }

    [Fact]
    public void Equality_DistinguishesSharedFromIndependentNumbersAndComparesSharedValues()
    {
        var shared = (Parameter("k", 1.0) * X + Parameter("k", 1.0) * Y).Build();
        var independent = (Parameter(1.0) * X + Parameter(1.0) * Y).Build();

        shared.ShouldNotBe(independent);
        shared.WithParameter("k", 2.0).ShouldNotBe(shared);
        shared.WithParameter("k", 2.0).WithParameter("k", 1.0).ShouldBe(shared);
        shared.WithParameter("k", 2.0).WithParameter("k", 1.0).GetHashCode().ShouldBe(shared.GetHashCode());
    }

    [Fact]
    public void Edit_LeavesTheParentItsValuesAndItsHashCodeUnchanged()
    {
        var parent = CreateThreeCoordinateExpression();
        var hashCode = parent.GetHashCode();
        var text = parent.ToInfixString(InfixConstantNotation.MarkAll);
        var root = parent.Root;

        ExpressionTree[] edits =
        [
            parent.WithParameter("a", 5.0),
            parent.WithParameterValues([5.0, 6.0, 7.0]),
            parent.RootPoint.Child(1).ReplaceWith((Parameter("a", 9.0) + Parameter("b", 8.0)).Build()),
            parent.ReplaceMany([(parent.RootPoint.Child(0).Child(1), X.Build()), (parent.RootPoint.Child(1), Y.Build())])
        ];

        edits.ShouldAllBe(edit => !edit.Equals(parent));
        parent.Root.ShouldBeSameAs(root);
        parent.GetHashCode().ShouldBe(hashCode);
        parent.ToInfixString(InfixConstantNotation.MarkAll).ShouldBe(text);
        parent.GetParameters<double>().GetValues().ShouldBe([1.0, 0.0, 0.0]);
        parent.ShouldBe(CreateThreeCoordinateExpression());
    }

    [Fact]
    public void Replace_KeepsTheValueOfANameThatStaysAndImportsTheValueOfANewName()
    {
        var recipient = (Parameter("k", 1.0) * X + Y).Build();
        var donor = (Parameter("k", 9.0) * Parameter("m", 7.0)).Build();

        var edited = recipient.Replace(recipient.RootPoint.Child(1), donor);

        edited.GetParameter<double>("k").Value.ShouldBe(1.0);
        edited.GetParameter<double>("m").Value.ShouldBe(7.0);
        edited.ToInfixString().ShouldBe("((1 * x) + (1 * 7))");
        donor.GetParameter<double>("k").Value.ShouldBe(9.0);
    }

    // The only use of the name disappears with the replaced part, so nothing of the recipient's value is left.
    [Fact]
    public void Replace_OfTheLastUseTakesTheValueOfTheDonor()
    {
        var recipient = (Parameter("k", 1.0) * X).Build();
        var donor = Parameter("k", 9.0).Build();

        var edited = recipient.Replace(recipient.RootPoint.Child(0), donor);

        // Both occurrences are the same node. Only the value tells them apart.
        recipient.Root.GetChild(0).ShouldBe(donor.Root);
        edited.ToInfixString().ShouldBe("(9 * x)");
    }

    [Fact]
    public void Replace_OfTheLastUseDropsTheValue()
    {
        var expression = (Parameter("k", 1.0) * X + Parameter("m", 2.0) * Y).Build();

        var edited = expression.Replace(expression.RootPoint.Child(1), X.Build());

        edited.GetParameters().Select(parameter => parameter.Name).ShouldBe(["k"]);
        edited.TryGetParameter("m", out _).ShouldBeFalse();
        edited.ShouldBe((Parameter("k", 1.0) * X + X).Build());
    }

    [Fact]
    public void Replace_KeepsTheValueWhileAnotherUseStays()
    {
        var expression = (Parameter("k", 1.0) * X + Parameter("k", 1.0) * Y).Build();

        var edited = expression.Replace(expression.RootPoint.Child(0), X.Build());

        edited.ShouldBe((X + Parameter("k", 1.0) * Y).Build());
    }

    [Fact]
    public void Replace_WithADonorPointBringsTheValuesOfItsExpression()
    {
        var recipient = (X + Y).Build();
        var donor = (Parameter("k", 5.0) * X + Parameter("m", 6.0)).Build();

        var edited = recipient.RootPoint.Child(0).ReplaceWith(donor.RootPoint.Child(1));

        edited.ShouldBe((Parameter("m", 6.0) + Y).Build());
    }

    [Fact]
    public void Replace_WithTheSamePartReturnsTheExpressionItself()
    {
        var expression = (Parameter("k", 1.0) * X + Parameter("k", 1.0) * Y).Build();

        expression.RootPoint.Child(0).ReplaceWith(expression.RootPoint.Child(0)).ShouldBeSameAs(expression);
    }

    [Fact]
    public void Replace_RejectsAnotherDeclarationOfANameThatStays()
    {
        var recipient = (Parameter("k", 1.0) * X + Y).Build();
        var donor = Parameter("k", 1.0, minimum: 0.0).Build();

        var error = Should.Throw<ArgumentException>(() => recipient.Replace(recipient.RootPoint.Child(1), donor));

        error.Message.ShouldContain("'k'");
        recipient.ShouldBe((Parameter("k", 1.0) * X + Y).Build());
        // Without a remaining use, the declaration of the donor takes over.
        recipient.Replace(recipient.RootPoint.Child(0), donor).GetParameter<double>("k").Minimum.ShouldBe(0.0);
    }

    [Fact]
    public void ReplaceMany_KeepsAStayingValueAndTakesTheFirstOfSeveralNewValues()
    {
        var expression = (Parameter("k", 1.0) + (X + Y)).Build();
        var sum = expression.RootPoint.Child(1);

        var edited = expression.ReplaceMany(
        [
            (sum.Child(0), (Parameter("k", 8.0) * Parameter("m", 2.0)).Build()),
            (sum.Child(1), Parameter("m", 3.0).Build())
        ]);

        edited.GetParameter<double>("k").Value.ShouldBe(1.0);
        edited.GetParameter<double>("m").Value.ShouldBe(2.0);
    }

    [Fact]
    public void FromNode_RejectsNodesWithoutTheValuesOfTheirNames()
    {
        var root = (Parameter("k", 1.0) * X).Build().Root;

        Should.Throw<ArgumentException>(() => ExpressionTree.FromNode(root)).Message.ShouldContain("'k'");
        ExpressionTree.FromNode(root.GetChild(1)).ShouldBe(X.Build());
    }

    [Fact]
    public void FromNode_WithAGeneratorReusesTheValuesOfTheSourceAndStartsTheOthers()
    {
        var k = Symbols.Parameter("k", 1.0);
        var m = Symbols.Parameter("m", new UniformDoubleDistribution(0.0, 10.0));
        var random = new SequenceRandomNumberGenerator(0.25, 0.75);
        var root = Symbols.Addition.CreateNode(k.CreateNode(random), Symbols.Addition.CreateNode(m.CreateNode(random), k.CreateNode(random)));
        var source = (Parameter("k", 9.0) * X).Build();
        var otherDeclaration = Parameter("k", 9.0, minimum: 0.0).Build();
        var sameDeclaration = Parameter(k, 9.0).Build();

        ExpressionTree.FromNode(root, random).ShouldBe((Parameter(k) + (Parameter(m, 2.5) + Parameter(k))).Build());
        ExpressionTree.FromNode(root, random, sameDeclaration).ToInfixString().ShouldBe("(9 + (7.5 + 9))");
        ExpressionTree.FromNode(k.CreateNode(random), random, otherDeclaration).GetParameter<double>("k").Value.ShouldBe(1.0);
        ExpressionTree.FromNode(X.Build().Root, random, source).ShouldBe(X.Build());
    }

    // y = 2 (x1 + x2) - 3. The single slope sums the contributions of both uses.
    [Fact]
    public void Fitting_ChangesASharedNumberAtAllItsUses()
    {
        var data = new RegressionData(
            new DataFrame([new Series<double>("x", [0.0, 1.0, 2.0, 5.0]), new Series<double>("y", [1.0, 3.0, 0.0, 2.0])]),
            new Series<double>("target", [-1.0, 5.0, 1.0, 11.0]));
        var expression = (Parameter("k", 0.5) * X + Parameter("k", 0.5) * Y + Parameter(0.0)).Build();

        NumericParameterFitter.TryFit(expression, data, 100, out var fitted, TestContext.Current.CancellationToken).ShouldBeTrue();

        fitted.GetParameters().Count.ShouldBe(2);
        fitted.GetParameter<double>("k").Value.ShouldBe(2.0, 1e-8);
        fitted.GetParameters<double>()[1].Value.ShouldBe(-3.0, 1e-8);
        expression.GetParameter<double>("k").Value.ShouldBe(0.5);
    }

    [Fact]
    public void AConflict_NamesTheDifference()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-AT");

            GetConflict(Parameter("n", 2), Parameter("n", 2.0))
                .ShouldStartWith("The declarations of the parameter 'n' differ in their type: Int32 and Float64.");
            GetConflict(Parameter("n", 2.5, minimum: 0.5), Parameter("n", 2.5, maximum: 3.0))
                .ShouldStartWith("The declarations of the parameter 'n' differ in their bounds: at least 0.5 and at most 3.");
            GetConflict(Parameter(Symbols.Parameter("n", 0.5)), Parameter(Symbols.Parameter("n", 1.5)))
                .ShouldStartWith("The declarations of the parameter 'n' differ in their start: 0.5 and 1.5.");
            GetConflict(Parameter(Symbols.Parameter("n", 0.5)), Parameter(Symbols.Parameter("n", new UniformDoubleDistribution(0.0, 1.0))))
                .ShouldStartWith("The declarations of the parameter 'n' differ in their start.");
            var resampled = Symbols.Parameter("n", 0.5, perturbation: new ResampleInitialNumericPerturbation());
            GetConflict(Parameter(Symbols.Parameter("n", 0.5)), Parameter(resampled))
                .ShouldStartWith("The declarations of the parameter 'n' differ in their mutation.");
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        static string GetConflict(ExpressionDraft first, ExpressionDraft second) =>
            Should.Throw<InvalidOperationException>(() => (first + second).Build()).Message;
    }

    [Fact]
    public void Replace_NamesTheDifferenceBetweenTheDeclarations()
    {
        var recipient = (Parameter("k", 1.0) * X).Build();
        var donor = Parameter("k", 1.0, minimum: 0.0, maximum: 2.0).Build();

        Should.Throw<ArgumentException>(() => recipient.Replace(recipient.RootPoint.Child(1), donor))
            .Message.ShouldBe("The declarations of the parameter 'k' differ in their bounds: none and 0 to 2.");
    }
}
