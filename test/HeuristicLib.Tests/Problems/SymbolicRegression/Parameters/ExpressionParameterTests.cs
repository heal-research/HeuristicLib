using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Parameters;

/// <summary>Checks how the adjustable numbers of an expression are listed, addressed and changed.</summary>
public sealed class ExpressionParameterTests
{
    private static readonly FunctionSymbol Line = Symbols.Define("line", x => Parameter("slope", 1.0) * x + Parameter("offset", 0.0));

    // The order follows the nodes from the root, a function's own numbers before its arguments, a shared number at its first use.
    [Fact]
    public void GetParameters_FollowsTheNodesFromTheRoot()
    {
        var expression = (Line.Call(Parameter("k", 3.0) * Variable("x")) + (Parameter(4) + Parameter("k", 3.0) * Parameter(5.0))).Build();

        expression.GetParameters().Select(parameter => parameter.Name).ShouldBe(["slope", "offset", "k", null, null]);
        expression.GetParameters<double>().GetValues().ShouldBe([1.0, 0.0, 3.0, 5.0]);
        expression.GetParameters<int>().GetValues().ShouldBe([4]);
    }

    [Fact]
    public void WithParameterValues_ChangesOnlyTheGivenNumbers()
    {
        var expression = (Parameter(1.0) + Parameter(2.0) * Variable("x")).Build();

        var edited = expression.WithParameterValues([expression.GetParameters<double>()[1]], [7.0]);

        edited.GetParameters<double>().GetValues().ShouldBe([1.0, 7.0]);
        edited.Root.GetChild(0).ShouldBeSameAs(expression.Root.GetChild(0));
        edited.Root.GetChild(1).GetChild(1).ShouldBeSameAs(expression.Root.GetChild(1).GetChild(1));
    }

    [Fact]
    public void WithParameterValues_ReturnsTheExpressionItselfIfNothingChanges()
    {
        var expression = (Parameter(1.0) + Parameter("k", 0.0)).Build();

        expression.WithParameterValues([1.0, 0.0]).ShouldBeSameAs(expression);
        // The sign of zero can change a result.
        expression.WithParameterValues([1.0, -0.0]).ShouldNotBeSameAs(expression);
    }

    [Fact]
    public void WithParameterValues_RejectsTheWholeEditIfOneValueIsInvalid()
    {
        var expression = (Parameter(1.0) + Parameter("width", 2.0, minimum: 0.5, maximum: 3.0)).Build();

        var error = Should.Throw<ArgumentException>(() => expression.WithParameterValues([5.0, 4.0]));

        error.Message.ShouldContain("'width'");
        error.Message.ShouldContain("between 0.5 and 3");
        expression.GetParameters<double>().GetValues().ShouldBe([1.0, 2.0]);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void WithParameterValues_RejectsAnotherNumberOfValues(int count)
    {
        var expression = (Parameter(1.0) + Parameter(2.0)).Build();

        Should.Throw<ArgumentException>(() => expression.WithParameterValues(new double[count])).ParamName.ShouldBe("values");
    }

    [Fact]
    public void WithParameterValues_RejectsAnEntryOfAnotherExpressionEvenIfThatIsEqual()
    {
        var expression = Parameter("k", 1.0).Build();
        var equalExpression = Parameter("k", 1.0).Build();
        var edited = expression.WithParameter("k", 2.0);
        var staleEntry = expression.GetParameter<double>("k");

        Should.Throw<ArgumentException>(() => edited.WithParameter(staleEntry, 3.0)).Message.ShouldContain("another expression");
        Should.Throw<ArgumentException>(() => equalExpression.WithParameter(staleEntry, 3.0));
        expression.WithParameter(staleEntry, 3.0).GetParameter<double>("k").Value.ShouldBe(3.0);
    }

    [Fact]
    public void WithParameterValues_RejectsAnEntryThatAppearsTwice()
    {
        var expression = (Parameter("k", 1.0) * Parameter("k", 1.0)).Build();
        var entry = expression.GetParameter<double>("k");

        Should.Throw<ArgumentException>(() => expression.WithParameterValues([entry, entry], [2.0, 2.0])).Message.ShouldContain("more than once");
    }

    [Fact]
    public void Entries_AreEqualIfTheyStandForTheSameNumberOfTheSameExpression()
    {
        var expression = (Parameter("k", 1.0) + Parameter(1.0)).Build();
        var equalExpression = (Parameter("k", 1.0) + Parameter(1.0)).Build();

        expression.GetParameter("k").ShouldBe(expression.GetParameters()[0]);
        expression.GetParameter("k").GetHashCode().ShouldBe(expression.GetParameters()[0].GetHashCode());
        expression.GetParameters()[1].ShouldNotBe(expression.GetParameters()[0]);
        equalExpression.GetParameter("k").ShouldNotBe(expression.GetParameter("k"));
    }

    [Fact]
    public void GetParameter_FindsOnlyNamesSharedByTheWholeExpression()
    {
        var expression = (Line.Call(Variable("x")) * Parameter("k", 2.0)).Build();

        expression.GetParameter<double>("k").Value.ShouldBe(2.0);
        expression.TryGetParameter("slope", out _).ShouldBeFalse();
        Should.Throw<ArgumentException>(() => expression.GetParameter("slope")).Message.ShouldContain("'slope'");
        Should.Throw<ArgumentException>(() => expression.GetParameter<int>("k"));
    }

    [Fact]
    public void WithParameter_AtAPointChangesTheNumbersOfThatOccurrence()
    {
        var expression = (Line.Call(Variable("x")) + Line.Call(Variable("x"))).Build();
        var second = expression.RootPoint.Child(1);

        var edited = expression.WithParameter(second, "slope", 5.0);

        edited.GetParameters<double>().GetValues().ShouldBe([1.0, 0.0, 5.0, 0.0]);
        edited.RootPoint.Child(1).GetParameter<double>("slope").Value.ShouldBe(5.0);
        edited.RootPoint.Child(0).GetParameter<double>("slope").Value.ShouldBe(1.0);
        Should.Throw<ArgumentException>(() => expression.WithParameter(second, "width", 1.0)).Message.ShouldContain("'width'");
        Should.Throw<ArgumentException>(() => edited.WithParameter(second, "slope", 1.0)).ParamName.ShouldBe("point");
    }

    [Fact]
    public void PointGetParameters_ListsTheNumbersOfTheOccurrenceWithoutItsChildren()
    {
        var expression = (Parameter("k", 7.0) + Line.Call(Parameter("k", 7.0) * Parameter(8.0))).Build();
        var call = expression.RootPoint.Child(1);

        call.GetParameters().Select(parameter => parameter.Name).ShouldBe(["slope", "offset"]);
        call.Child(0).GetParameters().ShouldBeEmpty();
        call.Child(0).Child(0).GetParameters().ShouldBe([expression.GetParameter("k")]);
        call.Child(0).Child(1).GetParameters().ShouldHaveSingleItem().As<double>().Value.ShouldBe(8.0);
    }

    [Fact]
    public void BoundsAndValues_FollowTheOrderOfTheEntries()
    {
        var expression = (Parameter(1.0, minimum: 0.0) + Parameter(2.0, maximum: 5.0) + Parameter(3, minimum: -1)).Build();

        var (minimum, maximum) = expression.GetParameters<double>().GetBounds();
        var (integerMinimum, integerMaximum) = expression.GetParameters<int>().GetBounds();

        minimum.ShouldBe([0.0, double.NegativeInfinity]);
        maximum.ShouldBe([double.PositiveInfinity, 5.0]);
        integerMinimum.ShouldBe([-1]);
        integerMaximum.ShouldBe([int.MaxValue]);
    }

    [Fact]
    public void CopyTo_FillsTheStartOfTheDestinationAndRejectsAShortOne()
    {
        var parameters = (Parameter(1.0, minimum: 0.0) + Parameter(2.0, maximum: 5.0)).Build().GetParameters<double>();
        double[] values = [9.0, 9.0, 9.0];
        double[] minimum = [9.0, 9.0, 9.0];
        double[] maximum = [9.0, 9.0, 9.0];

        parameters.CopyValuesTo(values);
        parameters.CopyBoundsTo(minimum, maximum);

        values.ShouldBe([1.0, 2.0, 9.0]);
        minimum.ShouldBe([0.0, double.NegativeInfinity, 9.0]);
        maximum.ShouldBe([double.PositiveInfinity, 5.0, 9.0]);
        Should.Throw<ArgumentException>(() => parameters.CopyValuesTo(new double[1])).ParamName.ShouldBe("destination");
        Should.Throw<ArgumentException>(() => parameters.CopyBoundsTo(minimum, new double[1])).ParamName.ShouldBe("maximum");
        Should.Throw<ArgumentException>(() => parameters.CopyBoundsTo(minimum, minimum)).ParamName.ShouldBe("maximum");
    }

    [Fact]
    public void GetValues_ReturnsACopy()
    {
        var expression = Parameter(1.0).Build();

        expression.GetParameters<double>().GetValues()[0] = 5.0;

        expression.GetParameters<double>().GetValues().ShouldBe([1.0]);
    }
}
