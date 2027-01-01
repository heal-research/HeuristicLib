using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Mutators;

public sealed class ChildPromotionMutatorTests
{
    private static readonly ExpressionTreeSearchSpace Plain = new(15, 6, [Symbols.Addition, Symbols.Multiplication, Symbols.Logarithm, Symbols.Variable(["x", "y"]), Symbols.Parameter("a", 1.0)]);

    [Fact]
    public void EveryChildOfEveryOperation_CanTakeItsPlace()
    {
        var random = RandomNumberGenerator.Create(1);
        var parent = (Log(Variable("x")) + Variable("y") * Parameter("a", 7.0)).Build(Plain);

        var children = Enumerable.Range(0, 500).Select(_ => ChildPromotionMutator.Mutate(parent, random, Plain)).ToArray();

        children.Select(child => child.ToInfixString()).Distinct().Order().ShouldBe(["(log(x) + 7)", "(log(x) + y)", "(x + (y * 7))", "(y * 7)", "log(x)"], ignoreOrder: true);
        children.Where(child => child.TryGetParameter("a", out _)).Select(child => child.GetParameter("a").Number).Distinct().ShouldBe([7.0]);
    }

    // Only the sum has a child that is a logarithm of a variable. The condition of the selection is no number.
    [Fact]
    public void OnlyFittingChildren_AreUsed()
    {
        var model = new Nonterminal("model");
        var logarithms = new ExpressionTreeSearchSpace(grammar: new ExpressionGrammar(model, model.ProducesAny(model + model, Log(Variable("x")))));
        var selections = new ExpressionTreeSearchSpace(9, 4, [Symbols.If, Symbols.Variable(["x", "y", "b"])], new DataSchema([new("x"), new("y"), new("b", DType.Boolean)])).ForResult(new ExpressionType());
        var random = RandomNumberGenerator.Create(1);

        for (var i = 0; i < 50; i++)
        {
            ChildPromotionMutator.Mutate(InfixExpressionParser.Parse("log(x) + log(x)"), random, logarithms).ToInfixString().ShouldBe("log(x)");
            ChildPromotionMutator.Mutate(InfixExpressionParser.Parse("if(b, x, y)"), random, selections).ToInfixString().ShouldBeOneOf("x", "y");
        }

        var fixedFormula = InfixExpressionParser.Parse("log(x)");
        ChildPromotionMutator.Mutate(fixedFormula, random, logarithms).ShouldBeSameAs(fixedFormula);
    }

    [Fact]
    public void ALeaf_StaysAsItIs()
    {
        var leaf = Variable("x").Build();

        ChildPromotionMutator.Mutate(leaf, RandomNumberGenerator.Create(1), Plain).ShouldBeSameAs(leaf);
    }
}
