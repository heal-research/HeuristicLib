using System.Globalization;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class ParameterSymbolTests
{
    // Both bounds are inclusive. Without a bound, every finite value is valid.
    [Theory]
    [InlineData(-1.0000000000000002, false)] // Math.BitDecrement(-1.0)
    [InlineData(-1.0, true)]
    [InlineData(3.0, true)]
    [InlineData(3.0000000000000004, false)] // Math.BitIncrement(3.0)
    [InlineData(double.NaN, false)]
    [InlineData(double.NegativeInfinity, false)]
    [InlineData(double.PositiveInfinity, false)]
    public void IsValidValue_ChecksTheInclusiveBounds(double value, bool isValid)
    {
        var bounded = Symbols.Parameter("k", 0.0, minimum: -1.0, maximum: 3.0);

        bounded.IsValidValue(value).ShouldBe(isValid);
        if (isValid)
            bounded.ThrowIfInvalidValue(value);
        else
            Should.Throw<ArgumentOutOfRangeException>(() => bounded.ThrowIfInvalidValue(value)).Message.ShouldContain("'k'");
        Symbols.Parameter().IsValidValue(value).ShouldBe(double.IsFinite(value));
    }

    [Fact]
    public void Declaration_RejectsAStartOutsideItsBounds()
    {
        Should.Throw<ArgumentException>(() => Symbols.Parameter("k", 4.0, maximum: 3.0)).Message.ShouldContain("'k'");
        Should.Throw<ArgumentException>(() => Symbols.Parameter(double.NaN));
        Should.Throw<ArgumentException>(() => Symbols.Parameter(0, minimum: 1));
        Symbols.Parameter(3.0, maximum: 3.0).Maximum.ShouldBe(3.0);
    }

    [Fact]
    public void Declaration_RejectsInvalidBoundsAndNames()
    {
        Should.Throw<ArgumentException>(() => Symbols.Parameter(1.0, minimum: 2.0, maximum: 1.0));
        Should.Throw<ArgumentException>(() => Symbols.Parameter(1.0, minimum: double.NaN));
        Should.Throw<ArgumentException>(() => Symbols.Parameter(1.0, maximum: double.PositiveInfinity));
        Should.Throw<ArgumentOutOfRangeException>(() => Symbols.Parameter(1, minimum: 0.5));
        Should.Throw<ArgumentOutOfRangeException>(() => Symbols.Parameter(1, maximum: 2147483648.0));
        Should.Throw<ArgumentException>(() => Symbols.Parameter(" ", 1.0));
    }

    [Fact]
    public void WithBounds_ReplacesBothBoundsAndKeepsTheRest()
    {
        var original = Symbols.Parameter("k", 1.0, minimum: 0.0, maximum: 2.0, perturbation: new ResampleInitialNumericPerturbation());

        var changed = original.WithBounds(maximum: 5.0);

        changed.ShouldBe(Symbols.Parameter("k", 1.0, maximum: 5.0, perturbation: new ResampleInitialNumericPerturbation()));
        original.Minimum.ShouldBe(0.0);
        Should.Throw<ArgumentException>(() => original.WithBounds(minimum: 1.5));
    }

    [Fact]
    public void CreateNode_DrawsAgainUntilTheStartIsValid()
    {
        var symbol = Symbols.Parameter(new UniformDoubleDistribution(-1.0, 1.0), minimum: 0.0);

        var node = symbol.CreateNode(new SequenceRandomNumberGenerator(0.25, 0.0, 0.75));

        node.ShouldBeAssignableTo<ExpressionNode<double>>().Value.ShouldBe(0.5);
    }

    [Fact]
    public void CreateNode_ReportsADistributionThatNeverMeetsTheBounds()
    {
        var symbol = Symbols.Parameter("k", new UniformDoubleDistribution(-2.0, -1.0), minimum: 0.0);

        var error = Should.Throw<InvalidOperationException>(() => ExpressionDraft.Parameter(symbol).Build(RandomNumberGenerator.Create(1)));

        error.Message.ShouldContain("'k'");
    }

    [Fact]
    public void CreateNode_RejectsAnInvalidValueAndANamedParameter()
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Symbols.Parameter(1.0, minimum: 0.0).CreateNode(-1.0));
        Should.Throw<InvalidOperationException>(() => Symbols.Parameter("k", 1.0).CreateNode(1.0)).Message.ShouldContain("'k'");
    }

    // Bounds of 0 and -0 allow the same values, so the order of the uses must not decide which one is reported.
    [Fact]
    public void ABound_HasNoSignOfZero()
    {
        var positive = ExpressionDraft.Parameter("k", 1.0, minimum: 0.0);
        var negative = ExpressionDraft.Parameter("k", 1.0, minimum: -0.0);

        foreach (var draft in new[] { positive + negative, negative + positive })
        {
            var minimum = draft.Build().GetParameter<double>("k").Minimum.ShouldNotBeNull();
            double.IsNegative(minimum).ShouldBeFalse();
        }

        double.IsNegative(Symbols.Parameter(-1.0, maximum: -0.0).Maximum.ShouldNotBeNull()).ShouldBeFalse();
    }

    // At a bound, the only possible step leads inside. Otherwise a draw decides.
    [Theory]
    [InlineData(0, 0.5, 1)]
    [InlineData(2, 0.0, 1)]
    [InlineData(1, 0.0, 2)]
    [InlineData(1, 0.5, 0)]
    public void AnInteger_MutatesByOneWithinItsBounds(int value, double draw, int expected)
    {
        var parent = ExpressionDraft.Parameter(value, minimum: 0, maximum: 2).Build();

        var offspring = LocalPerturbationMutator.Mutate(parent, new SequenceRandomNumberGenerator(draw), LocalPerturbationTargets.All);

        offspring.GetParameters<int>().GetValues().ShouldBe([expected]);
    }

    [Fact]
    public void AMutation_ThatLeavesTheBoundsIsDiscarded()
    {
        var symbol = Symbols.Parameter(1.0, maximum: 1.5, perturbation: new AdditiveNumericPerturbation(new UniformDoubleDistribution(1.0, 1.0)));
        var parent = ExpressionDraft.Parameter(symbol).Build();

        LocalPerturbationMutator.Mutate(parent, new SequenceRandomNumberGenerator(0.0), LocalPerturbationTargets.All).ShouldBeSameAs(parent);
    }

    [Theory]
    [InlineData(2147483648.0)]
    [InlineData(-2147483649.0)]
    [InlineData(3e9)]
    [InlineData(2.5)]
    public void AnInteger_RejectsANumberThatIsNoInt32(double value)
    {
        var expression = ExpressionDraft.Parameter("n", 2).Build();
        var function = Symbols.Define("shifted", x => x + ExpressionDraft.Parameter("n", 2));
        var call = function.Call(ExpressionDraft.Variable("x")).Build();
        var space = new ExpressionTreeSearchSpace(5, 3, [function, Symbols.Variable(["x"])]);

        Should.Throw<ArgumentException>(() => expression.WithParameter("n", value)).Message.ShouldContain("Its values are integers between -2147483648 and 2147483647.");
        Should.Throw<ArgumentException>(() => call.WithParameter(call.RootPoint, "n", value));
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse(string.Create(CultureInfo.InvariantCulture, $"shifted(x, {value})"), space));
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse(string.Create(CultureInfo.InvariantCulture, $"shifted(x, param(n, {value}))"), space));
    }

    [Theory]
    [InlineData(-2147483648.0)]
    [InlineData(2147483647.0)]
    public void AnInteger_AcceptsTheWholeRangeOfInt32(double value)
    {
        ExpressionDraft.Parameter("n", 2).Build().WithParameter("n", value).GetParameter<int>("n").Value.ShouldBe((int)value);
    }

    // The sign of a zero can decide the sign of an infinity, so it counts wherever a value is stored.
    [Fact]
    public void AValue_IncludesTheSignOfZero()
    {
        var scaled = Symbols.Define("scaled", x => ExpressionDraft.Parameter("slope", 0.0) * x);
        ExpressionTree[] expressions =
        [
            (ExpressionDraft.Constant(1.0) / ExpressionDraft.Parameter(0.0)).Build(),
            (ExpressionDraft.Constant(1.0) / ExpressionDraft.Parameter("k", 0.0)).Build(),
            (ExpressionDraft.Constant(1.0) / scaled.Call(ExpressionDraft.Constant(1.0))).Build()
        ];

        foreach (var positive in expressions)
        {
            var negative = positive.WithParameterValues([-0.0]);

            negative.ShouldNotBe(positive);
            negative.GetHashCode().ShouldNotBe(positive.GetHashCode());
            negative.ShouldBe(positive.WithParameterValues([-0.0]));
            positive.EvaluateRow(("x", 0.0)).ShouldBe(double.PositiveInfinity);
            negative.EvaluateRow(("x", 0.0)).ShouldBe(double.NegativeInfinity);
            positive.RootPoint.Child(1).ReplaceWith(negative.RootPoint.Child(1)).ShouldBe(negative);
            positive.ReplaceMany([(positive.RootPoint.Child(1), negative.RootPoint.Child(1).ToExpression())]).ShouldBe(negative);
        }
    }

    // An Int32 has only one zero.
    [Fact]
    public void AnInteger_HasNoNegativeZero()
    {
        var shifted = Symbols.Define("shifted", x => x + ExpressionDraft.Parameter("n", 0));
        var space = new ExpressionTreeSearchSpace(5, 3, [shifted, Symbols.Variable(["x"])]);
        var quotient = (ExpressionDraft.Constant(1.0) / ExpressionDraft.Parameter("n", 0)).Build();
        var call = shifted.Call(ExpressionDraft.Variable("x")).Build(space);

        quotient.WithParameter("n", -0.0).ShouldBeSameAs(quotient);
        call.WithParameter(call.RootPoint, "n", -0.0).ShouldBeSameAs(call);
        InfixExpressionParser.Parse("shifted(x, -0)", space).ShouldBe(call);
        InfixExpressionParser.Parse("shifted(x, param(n, int(-0)))", space).ShouldBe(call);
        InfixExpressionParser.Parse("1 / param(n, int(-0))").ShouldBe(quotient);
    }

    [Fact]
    public void ADeclaredStart_IncludesTheSignOfZero()
    {
        Symbols.Parameter("k", -0.0).ShouldNotBe(Symbols.Parameter("k", 0.0));
        Should.Throw<InvalidOperationException>(() => (ExpressionDraft.Parameter("k", -0.0) + ExpressionDraft.Parameter("k", 0.0)).Build());
        Symbols.Define("f", x => x * ExpressionDraft.Parameter(-0.0)).ShouldNotBe(Symbols.Define("f", x => x * ExpressionDraft.Parameter(0.0)));
    }

    [Fact]
    public void AnEntry_ShowsItsValueIndependentlyOfTheCurrentCulture()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-AT");

            ExpressionDraft.Parameter("k", 1.5).Build().GetParameter("k").ToString().ShouldBe("k = 1.5");
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }
}
