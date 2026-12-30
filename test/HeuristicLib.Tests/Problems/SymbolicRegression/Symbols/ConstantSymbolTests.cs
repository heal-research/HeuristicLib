using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class ConstantSymbolTests
{
    [Fact]
    public void Equality_IncludesTheTypeTheNameAndTheSignOfZero()
    {
        Constant(2).Build().ShouldNotBe(Constant(2.0).Build());
        Constant(0.0).Build().ShouldNotBe(Constant(-0.0).Build());
        Constant(double.NaN).Build().ShouldBe(Constant(double.NaN).Build());
        Constant(true).Build().ShouldNotBe(Constant(false).Build());
        Constant(3.0, "three").Build().ShouldNotBe(Constant(3.0).Build());
        Constant(2).Build().ShouldBe(Constant(2).Build());
    }

    [Fact]
    public void AnInteger_EvaluatesAsAFloatingPointNumber()
    {
        var expression = (Variable("x") / Constant(2)).Build();

        expression.EvaluateSingleRow(("x", 5.0)).ShouldBe(2.5);
    }

    [Fact]
    public void ABoolean_CanBeWrittenAndEditedButNotEvaluated()
    {
        var expression = (Variable("x") * Constant(true)).Build();
        var point = expression.RootPoint.Child(1);

        var edited = expression.WithConstant(point, Symbols.Constant(false));

        expression.ToInfixString(InfixConstantNotation.MarkAll).ShouldBe("(x * fixed(true))");
        edited.ToInfixString(InfixConstantNotation.MarkAll).ShouldBe("(x * fixed(false))");
        Should.Throw<NotSupportedException>(() => expression.Compile()).Message.ShouldContain("'true'");
        Should.Throw<NotSupportedException>(() => expression.EvaluateSingleRow(("x", 1.0)));
        expression.WithConstant(point, Symbols.Constant(3)).EvaluateSingleRow(("x", 2.0)).ShouldBe(6.0);
    }

    [Theory]
    [InlineData("fixed(int(2))")]
    [InlineData("fixed(int(-2147483648))")]
    [InlineData("fixed(2)")]
    [InlineData("fixed(-0)")]
    [InlineData("fixed(true)")]
    [InlineData("fixed(false)")]
    [InlineData("param(int(2))")]
    [InlineData("param(k, 2)")]
    [InlineData("param(k, int(2))")]
    [InlineData("param(`learning rate`, 0.5)")]
    [InlineData("param(`nan`, 0.5)")]
    [InlineData("fixed(half, 0.5)")]
    [InlineData("fixed(two, int(2))")]
    [InlineData("fixed(`is on`, true)")]
    public void Text_KeepsTheKindAndTheTypeOfANumber(string text)
    {
        InfixExpressionParser.Parse(text).ToInfixString(InfixConstantNotation.MarkAll).ShouldBe(text);
    }

    [Theory]
    [InlineData("fixed(int(2.5))")]
    [InlineData("fixed(int(2147483648))")]
    [InlineData("param(true)")]
    [InlineData("param(k)")]
    [InlineData("param(k, x)")]
    [InlineData("param(1, 2)")]
    [InlineData("param(k, 1) + param(k, 2)")]
    [InlineData("param(k, 1) + param(k, int(1))")]
    [InlineData("param(` `, 1)")]
    [InlineData("param(k, NaN)")]
    [InlineData("fixed(` `, 1)")]
    [InlineData("fixed(pi)")]
    [InlineData("fixed(1, 2)")]
    public void Text_WithAnInvalidNumberIsRejected(string text)
    {
        Should.Throw<FormatException>(() => InfixExpressionParser.Parse(text));
    }

    // A text has no variables to reuse, so the message must say what to write in it.
    [Fact]
    public void Text_WithAParameterWrittenDifferentlyTellsHowToWriteIt()
    {
        var message = Should.Throw<FormatException>(() => InfixExpressionParser.Parse("param(k, 1) * x + param(k, 2)")).Message;

        message.ShouldContain("differ in their start: 1 and 2. Write it in the same way at every use.");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ADisplayName_MustNotBeBlank(string name)
    {
        Should.Throw<ArgumentException>(() => Symbols.Constant(1.0, name));
        Should.Throw<ArgumentException>(() => Constant(true, name));
    }
}
