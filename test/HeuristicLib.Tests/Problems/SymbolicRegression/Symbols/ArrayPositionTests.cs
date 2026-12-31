using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Checks elements and segments of arrays, from writing them to their variation.</summary>
public sealed class ArrayPositionTests
{
    private const int BlockRowCount = 4096;

    private static readonly DataFrame Data = new(
    [
        new Series<double>("x", [10.0, 20.0]),
        Series.FromRows("v", [[1.0, 2.0, 3.0, 4.0], [5.0, 6.0, 7.0, 8.0]]),
        Series.FromRows("n", [[1, 2], [3, 4]]),
        Series.FromRows("b", [[true, false], [false, false]]),
        new Series<double>("m", new NDArray<double>([2, 3, 2], [.. Enumerable.Range(1, 12).Select(i => (double)i)]))
    ]);

    [Theory]
    [InlineData("v[0]", new[] { 1.0, 5.0 })]
    [InlineData("v[^1]", new[] { 4.0, 8.0 })]
    [InlineData("v[1..3]", new[] { 2.0, 3.0, 6.0, 7.0 })]
    [InlineData("v[^2..]", new[] { 3.0, 4.0, 7.0, 8.0 })]
    [InlineData("v[..]", new[] { 1.0, 2.0, 3.0, 4.0, 5.0, 6.0, 7.0, 8.0 })]
    [InlineData("m[1]", new[] { 3.0, 4.0, 9.0, 10.0 })]
    [InlineData("m[1..]", new[] { 3.0, 4.0, 5.0, 6.0, 9.0, 10.0, 11.0, 12.0 })]
    [InlineData("m[2][0]", new[] { 5.0, 11.0 })]
    [InlineData("(v + x)[1..3][^1]", new[] { 13.0, 27.0 })]
    [InlineData("mean(v[0..2]) + x", new[] { 11.5, 25.5 })]
    public void APosition_SelectsWithinEachRow(string formula, double[] expected)
    {
        foreach (var optimize in new[] { false, true })
            InfixExpressionParser.Parse(formula).Compile(Data, optimize).Evaluate<double>(Data).Data.AsSpan().ToArray().ShouldBe(expected);
    }

    [Fact]
    public void Integers_AndTruthValuesKeepTheirType()
    {
        Variable("n")[1].Build().Compile(Data).Evaluate<int>(Data).GetValues().ToArray().ShouldBe([2, 4]);
        Variable("b")[..1].Build().Compile(Data).Evaluate<bool>(Data).Data.AsSpan().ToArray().ShouldBe([true, false]);
    }

    [Fact]
    public void EveryBlockOfRows_IsRead()
    {
        const int rowCount = (2 * BlockRowCount) + 1;
        var data = new DataFrame([new Series<double>("v", new NDArray<double>([rowCount, 3], [.. Enumerable.Range(0, 3 * rowCount).Select(i => (double)i)]))]);

        var elements = (Variable("v")[1] + Mean(Variable("v")[1..])).Build().EvaluateNumbers(data);

        elements.ShouldBe(Enumerable.Range(0, rowCount).Select(row => (3.0 * row) + 1.0 + (3.0 * row) + 1.5));
    }

    [Theory]
    [InlineData("v[4]", "Symbol 'element' finds no element at position 4 of an array with length 4 along its first dimension.")]
    [InlineData("v[^5]", "Symbol 'element' finds no element at position ^5 of an array with length 4 along its first dimension.")]
    [InlineData("v[2..5]", "Symbol 'segment' finds no elements in the segment 2..5 of an array with length 4 along its first dimension.")]
    [InlineData("v[3..^1]", "Symbol 'segment' finds no elements in the segment 3..^1 of an array with length 4 along its first dimension.")]
    [InlineData("x[0]", "Symbol 'element' needs an array in each row, not Float64.")]
    public void APositionOutsideTheArray_FailsWhenCompiled(string formula, string message)
    {
        Should.Throw<InvalidOperationException>(() => InfixExpressionParser.Parse(formula).Compile(Data)).Message.ShouldBe(message);
    }

    [Theory]
    [InlineData("v[3]", "v[3]", "v[3]", @"\mathrm{v}_{3}")]
    [InlineData("v[^1]", "v[^1]", "v[-1]", @"\mathrm{v}_{-1}")]
    [InlineData("v[10..20]", "v[10..20]", "v[10:20]", @"\mathrm{v}_{10:20}")]
    [InlineData("v[ 0 .. ^2 ]", "v[..^2]", "v[0:-2]", @"\mathrm{v}_{0:-2}")]
    [InlineData("v[^3..^0]", "v[^3..]", "v[-3:]", @"\mathrm{v}_{-3:}")]
    [InlineData("v[..]", "v[..]", "v[0:]", @"\mathrm{v}_{0:}")]
    [InlineData("(v + x)[1][2]", "(v + x)[1][2]", "(v + x)[1][2]", @"\left(\left((\mathrm{v} + \mathrm{x})\right)_{1}\right)_{2}")]
    [InlineData("-v[1]^2", "negate(pow(v[1], 2))", "(-math.pow(v[1], 2.0))", @"-\left(\left(\mathrm{v}\right)_{1}\right)^{2}")]
    public void Text_LooksLikeCSharpAndIsReadBack(string text, string infix, string python, string latex)
    {
        var expression = InfixExpressionParser.Parse(text);

        expression.ToInfixString().ShouldBe(infix);
        InfixExpressionParser.Parse(infix).ShouldBe(expression);
        expression.ToPythonString().ShouldBe(python);
        if (!text.StartsWith('-'))
        {
            expression.ToCSharpString().ShouldBe(infix);
            expression.ToLatexString().ShouldBe(latex);
        }
    }

    // The compiler counts every position from the start.
    [Fact]
    public void ACompiledExpression_ShowsItsPositions()
    {
        InfixExpressionParser.Parse("v[^1] + mean(m[^2..][0])").Compile(Data).ToString().ShouldBe("(v[3] + mean(m[1..3][0]))");
    }

    [Theory]
    [InlineData("v[]")]
    [InlineData("v[1.5]")]
    [InlineData("v[-1]")]
    [InlineData("v[x]")]
    [InlineData("v[^0]")]
    [InlineData("v[2..2]")]
    [InlineData("v[1")]
    public void TextWithoutAPosition_IsRejected(string text)
    {
        InfixExpressionParser.TryParse(text, out _).ShouldBeFalse();
    }

    [Fact]
    public void ADraft_TakesThePositionsOfCSharp()
    {
        var v = Variable("v");

        v[3].Build().ShouldBe(InfixExpressionParser.Parse("v[3]"));
        v[^1].Build().ShouldBe(InfixExpressionParser.Parse("v[^1]"));
        v[1..3].Build().ShouldBe(InfixExpressionParser.Parse("v[1..3]"));
        Should.Throw<ArgumentException>(() => v[^0]);
        Should.Throw<ArgumentException>(() => v[2..2]);
        Symbols.Define("last", x => x[^1]).Call(v).Build().Compile(Data).Evaluate<double>(Data).GetValues().ToArray().ShouldBe([4.0, 8.0]);
    }

    // The elements keep all values that are possible, and a segment is one of all pairs of its ends.
    [Fact]
    public void ADrawnPosition_CanBeEachOne()
    {
        var inputs = new DataSchema([new("v", DType.Float64, [4])]);
        var random = RandomNumberGenerator.Create(4);
        var elements = new ExpressionTreeSearchSpace(2, 2, [Symbols.Element, Symbols.Variable(["v"])], inputs).ForResult(new ExpressionType());
        var segments = new ExpressionTreeSearchSpace(2, 2, [Symbols.Segment, Symbols.Variable(["v"])], inputs);

        var elementCounts = CountValues<Index>(elements);
        elementCounts.Length.ShouldBe(4);
        elementCounts.ShouldAllBe(count => count > 190 && count < 310);
        var segmentCounts = CountValues<Range>(segments);
        segmentCounts.Length.ShouldBe(10);
        segmentCounts.ShouldAllBe(count => count > 60 && count < 140);

        int[] CountValues<T>(ExpressionTreeSearchSpace space)
            where T : IEquatable<T>
        {
            var values = new List<T>();
            while (values.Count < 1000)
            {
                if (GrowTreeCreator.Create(random, space).Root is ExpressionNode<T> node)
                    values.Add(node.Value);
            }

            return [.. values.CountBy(value => value).Select(entry => entry.Value)];
        }
    }

    [Theory]
    // The other ends of the segment are 2, 4, 5 and 6, and the other starts 0 and 2.
    [InlineData("mean(v[1..3])", 6)]
    [InlineData("mean(v[1..3] * v[1..3])", 2)]
    [InlineData("dot(v[1..3], w)", 0)]
    public void AMutation_ChangesTheLengthOnlyWhereItMay(string formula, int expectedLengthChangeCount)
    {
        var inputs = new DataSchema([new("v", DType.Float64, [6]), new("w", DType.Float64, [2])]);
        var space = new ExpressionTreeSearchSpace(9, 5, [Symbols.Mean, Symbols.Dot, Symbols.Multiplication, Symbols.Segment, Symbols.Variable(["v", "w"])], inputs).ForResult(new ExpressionType());
        var parent = InfixExpressionParser.Parse(formula, space);
        var point = parent.RootPoint.TraversePreOrder().First(candidate => candidate.Node.Symbol == Symbols.Segment);
        var random = RandomNumberGenerator.Create(4);

        var ranges = Enumerable.Range(0, 400)
            .Select(_ => LocalPerturbationMutator.Mutate(parent, random, [point], space))
            .Select(child => ((ExpressionNode<Range>)point.Rebind(child).Node).Value.GetOffsetAndLength(6))
            .Distinct()
            .ToArray();

        ranges.ShouldNotContain((1, 2));
        ranges.Count(range => range.Length == 2).ShouldBe(4);
        ranges.Count(range => range.Length != 2).ShouldBe(expectedLengthChangeCount);
    }

    [Fact]
    public void APositionOfAnotherLength_StaysAsItIs()
    {
        var inputs = new DataSchema([new("v", DType.Float64, [1])]);
        var space = new ExpressionTreeSearchSpace(3, 3, [Symbols.Segment, Symbols.Element, Symbols.Variable(["v"])], inputs);
        var parent = InfixExpressionParser.Parse("v[..1][0]", space);

        LocalPerturbationMutator.Mutate(parent, RandomNumberGenerator.Create(1), LocalPerturbationTargets.All, space).ShouldBeSameAs(parent);
    }
}
