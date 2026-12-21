namespace HEAL.HeuristicLib.Tests.Genotypes.SymbolicExpressions;

public sealed class LatexExpressionFormatterTests
{
    // LaTeX ends the optional degree at the first closing bracket outside braces, which a cube root in it contains.
    [Fact]
    public void Root_ProtectsTheDegreeWithBraces()
    {
        InfixExpressionParser.Parse("root(x, cbrt(y))").ToLatexString().ShouldBe(@"\sqrt[{\sqrt[3]{\mathrm{y}}}]{\mathrm{x}}");
    }
}
