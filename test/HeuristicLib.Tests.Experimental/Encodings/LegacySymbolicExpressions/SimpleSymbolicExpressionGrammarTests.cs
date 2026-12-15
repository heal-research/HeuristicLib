using HEAL.HeuristicLib.Encodings.LegacySymbolicExpressions;

namespace HEAL.HeuristicLib.Tests.Encodings.LegacySymbolicExpressions;

public sealed class SimpleSymbolicExpressionGrammarTests
{
    [Fact]
    public void AddSymbol_RegistersTheSymbolWithItsArityAndConnectsIt()
    {
        var grammar = new SimpleSymbolicExpressionGrammar();
        var function = new SimpleSymbol(1, 3);
        var terminal = new SimpleSymbol(0);

        grammar.AddSymbol(function);
        grammar.AddSymbol(terminal);

        grammar.ContainsSymbol(function).ShouldBeTrue();
        grammar.ContainsSymbol(terminal).ShouldBeTrue();
        grammar.GetMinimumSubtreeCount(function).ShouldBe(1);
        grammar.GetMaximumSubtreeCount(function).ShouldBe(3);
        grammar.GetMaximumSubtreeCount(terminal).ShouldBe(0);
        grammar.IsAllowedChildSymbol(grammar.StartSymbol, function).ShouldBeTrue();
        grammar.IsAllowedChildSymbol(grammar.StartSymbol, terminal).ShouldBeTrue();
        grammar.IsAllowedChildSymbol(function, function).ShouldBeTrue();
        grammar.IsAllowedChildSymbol(function, terminal).ShouldBeTrue();
        grammar.IsAllowedChildSymbol(function, grammar.StartSymbol).ShouldBeFalse();
    }
}
