using HEAL.HeuristicLib.SymbolicRegression.Legacy;
using SubtreeCrossover = HEAL.HeuristicLib.SymbolicRegression.Legacy.SubtreeCrossover;
using Symbol = HEAL.HeuristicLib.SymbolicRegression.Legacy.Symbol;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Legacy.Crossovers;

public sealed class SymbolicExpressionTreeCrossoverParameterSemanticsTests
{
    // probability: leaf points for NaN or probability <= 0; internal points for probability >= 1; retained unvalidated
    [Theory]
    [InlineData(double.NegativeInfinity, false)]
    [InlineData(-0.1, false)]
    [InlineData(0.0, false)]
    [InlineData(double.NaN, false)]
    [InlineData(1.0, true)]
    [InlineData(1.1, true)]
    [InlineData(double.PositiveInfinity, true)]
    public void InternalCrossoverPointProbability_SelectsLeafOrInternalPointsWithoutValidation(double value, bool prefersInternal)
    {
        // Parent 1 is A(x, x) and parent 2 is B(y, y), so A's leaves are the only leaf points and A the only internal one.
        var a = new SimpleSymbol(2);
        var b = new SimpleSymbol(2);
        var x = new SimpleSymbol(0);
        var y = new SimpleSymbol(0);
        var grammar = new SimpleSymbolicExpressionGrammar();
        foreach (var symbol in new[] { a, b, x, y })
        {
            grammar.AddSymbol(symbol);
        }

        var searchSpace = new SymbolicExpressionTreeSearchSpace(grammar);
        var random = RandomNumberGenerator.Create(0);
        var parent1 = CreateTree(grammar, random, a, x);
        var parent2 = CreateTree(grammar, random, b, y);
        var crossover = new SubtreeCrossover { InternalCrossoverPointProbability = value };

        var offspring = crossover.CrossParents(new Parents<SymbolicExpressionTree>(parent1, parent2), random, searchSpace);

        crossover.InternalCrossoverPointProbability.ShouldBe(value);
        var symbols = offspring.Root.IterateNodesPrefix().Skip(2).Select(node => node.Symbol).ToArray();
        if (prefersInternal)
        {
            // The internal point A takes the internal branch B(y, y).
            symbols.ShouldBe([b, y, y]);
        }
        else
        {
            // One leaf point x takes a leaf y.
            symbols[0].ShouldBe(a);
            symbols.Skip(1).ShouldBe([x, y], ignoreOrder: true);
        }
    }

    private static SymbolicExpressionTree CreateTree(SimpleSymbolicExpressionGrammar grammar, IRandomNumberGenerator random, Symbol function, Symbol terminal)
    {
        var tree = grammar.MakeStump(random);
        var branch = function.CreateTreeNode();
        branch.AddSubtree(terminal.CreateTreeNode());
        branch.AddSubtree(terminal.CreateTreeNode());
        tree.Root[0].AddSubtree(branch);

        return tree;
    }
}
