using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.Tests.Benchmarks;

public class ResultDigestTests
{
    [Fact]
    public void EveryPartOfAResult_ChangesTheDigest()
    {
        RealVector vector = new(1.0, 2.0), other = new(1.0, 3.0);
        ExpressionTree tree = Tree(constant: 2, "x"), equal = Tree(constant: 2, "x");

        // Equal content gives equal digests, whichever object holds it.
        ResultDigest.Of(tree).ShouldBe(ResultDigest.Of(equal));
        ResultDigest.Of(vector).ShouldBe(ResultDigest.Of(new RealVector(1.0, 2.0)));

        AllDiffer(vector, other, new RealVector(2.0, 1.0), new RealVector(1.0));
        AllDiffer(new Permutation(0, 1, 2), new Permutation(0, 2, 1));
        AllDiffer(tree, Tree(constant: 3, "x"), Tree(constant: 2, "z"), new ExpressionTree(tree.Root.GetChild(0)));
        AllDiffer(tree.Compile(), Tree(constant: 3, "x").Compile(), Tree(constant: 2, "z").Compile());
        AllDiffer(
            new EvaluatedCandidate<RealVector>(vector, 1.0), new EvaluatedCandidate<RealVector>(other, 1.0),
            new EvaluatedCandidate<RealVector>(vector, 2.0));
        AllDiffer((1, 2.0), (1, 3.0), (2, 2.0));
        AllDiffer(null, "null", "", 0, 0.0);
        AllDiffer("ab", new[] { "a", "b" }, new[] { "ab", "" }, new[] { "", "ab" });
        // Texts that imitate the end of a value and the start of the next.
        AllDiffer(new[] { "a;sb", "c" }, new[] { "a", "b;sc" });
        AllDiffer(new[] { "as", "b" }, new[] { "a", "sb" });
        AllDiffer(new object[] { new[] { 1 }, 2 }, new object[] { new[] { 1, 2 } });
        AllDiffer(new int[][] { [1], [2, 3] }, new int[][] { [1, 2], [3] }, new int[][] { [1, 2, 3] }, new[] { 1, 2, 3 });
    }

    [Fact]
    public void UnknownType_IsRejected()
    {
        Should.Throw<NotSupportedException>(() => ResultDigest.Of(new Version(1, 2))).Message.ShouldContain("System.Version");
    }

    [Fact]
    public void SequenceThatComputesItsItemsLater_IsRejected()
    {
        // Its items would be computed while they are hashed, which is after the timing.
        int[] items = [2, 1];

        Should.Throw<NotSupportedException>(() => ResultDigest.Of(items.Select(item => item + 1)));
        Should.Throw<NotSupportedException>(() => ResultDigest.Of(items.Order()));
        ResultDigest.Of(items.Order().ToList()).ShouldBe(ResultDigest.Of(new[] { 1, 2 }));
    }

    // Nine significant digits: the tenth is rounding, the ninth is a difference.
    [Theory]
    [InlineData(1.0, 1.0, Agreement.Same)]
    [InlineData(1.0, 1.0000000000000002, Agreement.Rounding)]
    [InlineData(1.0, 1.000000001, Agreement.Rounding)]
    [InlineData(1.0, 1.00000001, Agreement.Different)]
    [InlineData(1.0, double.NaN, Agreement.Different)]
    [InlineData(double.NaN, double.NaN, Agreement.Same)]
    [InlineData(0.0, -0.0, Agreement.Rounding)]
    [InlineData(double.PositiveInfinity, double.MaxValue, Agreement.Different)]
    public void Compare_TellsRoundingFromADifference(double first, double second, Agreement expected)
    {
        ResultDigest.Compare([ResultDigest.Of(first), ResultDigest.Of(second), ResultDigest.Of(first)]).ShouldBe(expected);
    }

    private static void AllDiffer(params object?[] results)
    {
        results.Select(result => ResultDigest.Of(result).Exact).ShouldBeUnique();
        results.Select(result => ResultDigest.Of(result).Rounded).ShouldBeUnique();
    }

    private static ExpressionTree Tree(double constant, string variable)
    {
        var left = new NumericConstantExpressionNode(new EvolvableConstantSymbol(), constant);
        var right = new VariableExpressionNode(new VariableSymbol(["x", "z"]), variable);
        return new ExpressionTree(new BinaryExpressionNode(Symbols.Multiplication, left, right));
    }
}
