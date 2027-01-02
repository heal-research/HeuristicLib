using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Categories;

/// <summary>A function from outside the library chooses by category in the same way as <see cref="Symbols.Switch"/>.</summary>
public sealed class OwnSwitchTests
{
    private static readonly DataFrame Table = new(
    [
        new CategoricalSeries("machine", ["mill", "press", "mill", "lathe", "lathe"]),
        new Series<double>("x", [1.0, 2.0, 3.0, 4.0, 5.0])
    ]);

    private static readonly LatheSymbol Lathe = new();

    [Fact]
    public void Evaluation_ChoosesForEachRow()
    {
        Lathe.Call(Variable("machine"), Variable("x"), Constant(-1.0)).Build().EvaluateNumbers(Table).ShouldBe([-1.0, -1.0, -1.0, 4.0, 5.0]);
    }

    [Fact]
    public void Creation_GivesItACategory()
    {
        var space = new ExpressionTreeSearchSpace(inputs: Table.Schema, symbols: [Lathe, Symbols.Addition, Symbols.Variable(["machine", "x"]), Symbols.Parameter()]);
        var random = RandomNumberGenerator.Create(seed: 1);
        var formulas = new ProbabilisticTreeCreator().Create(200, random, space);

        foreach (var formula in formulas)
        {
            space.Contains(formula).ShouldBeTrue();
            formula.Compile(Table.Schema).ResultType.ShouldBe(new ExpressionType());
            InfixExpressionParser.Parse(formula.ToInfixString(), space, NumericLiteralInterpretation.Evolvable).ShouldBe(formula);
        }

        formulas.ShouldContain(formula => formula.TraversePreOrder().Any(node => node.Symbol.Equals(Lathe)));
    }

    // The lathe has a line through (4, 9) and (5, 11), and the other targets have the mean 2.
    [Fact]
    public void Fitting_DividesTheRows()
    {
        var formula = Lathe.Call(Variable("machine"), (Parameter("slope", 0.5) * Variable("x")) + Parameter("offset", 0.5), Parameter("other", 0.5)).Build();
        var data = new RegressionData(Table, new Series<double>("y", [1.0, 2.0, 3.0, 9.0, 11.0]));

        var fitted = NumericParameterFitter.Fit(formula, data, 100, TestContext.Current.CancellationToken);

        foreach (var (name, value) in ((string, double)[])[("slope", 2.0), ("offset", 1.0), ("other", 2.0)])
            fitted.GetParameter<double>(name).Value.ShouldBe(value, 1e-7, name);
    }

    // Nobody knows the formula of an own function, so code calls it.
    [Fact]
    public void Code_CallsIt()
    {
        var formula = Lathe.Call(Variable("machine"), Variable("x"), Constant(0.5)).Build();

        formula.ToPythonString().ShouldBe("only_lathe(machine, x, 0.5)");
        formula.ToCSharpString().ShouldBe("only_lathe(machine, x, 0.5)");
    }

    [Fact]
    public void ACategoryWithoutAValue_IsNamed()
    {
        var formula = new LatheSymbol { Categories = ["lathe", "mill"], HasOtherwise = false }.Call(Variable("machine"), Variable("x"), Constant(0.5)).Build();

        Should.Throw<InvalidOperationException>(() => formula.Compile(Table.Schema)).Message.ShouldContain("has no value for the category 'press'");
    }

    public static TheoryData<string[], string> WrongLists => new()
    {
        { [], "'only_lathe' chooses by a list that needs at least one category." },
        { ["lathe", "lathe"], "'only_lathe' chooses by a list that has the category 'lathe' more than once." },
        { ["lathe", " "], "'only_lathe' chooses by a list that has an empty category." }
    };

    [Theory]
    [MemberData(nameof(WrongLists))]
    public void AWrongList_IsExplained(string[] categories, string message)
    {
        var symbol = new LatheSymbol { Categories = [.. categories], HasOtherwise = categories.Length != 2 };
        var formula = symbol.Call(Variable("machine"), Variable("x"), Constant(0.5)).Build();

        Should.Throw<InvalidOperationException>(() => formula.Compile(Table.Schema)).Message.ShouldContain(message);
        new ExpressionTreeSearchSpace(inputs: Table.Schema, symbols: [symbol, Symbols.Variable(["machine", "x"]), Symbols.Constant(0.5)]).Contains(formula).ShouldBeFalse();
    }

    // A category has no other type than any other, wherever its column stands.
    [Theory]
    [InlineData("machine,color,x")]
    [InlineData("x,color,machine")]
    public void AnOwnSymbol_SeesOnlyTheElementTypeOfACategory(string names)
    {
        var columns = names.Split(',');
        var schema = new DataSchema([.. columns.Select(name => name == "x" ? new ColumnSchema(name) : new ColumnSchema(name, [$"{name} 1", $"{name} 2"]))]);
        var symbol = new RecordingSymbol();
        var space = new ExpressionTreeSearchSpace(inputs: schema, symbols: [symbol, Symbols.Variable(columns), Symbols.Parameter()]);
        var random = RandomNumberGenerator.Create(seed: 1);

        foreach (var formula in new ProbabilisticTreeCreator().Create(50, random, space))
            new LocalPerturbationMutator().MutateCandidate(formula, random, space);

        symbol.Seen.ShouldBe([new ExpressionType(), new ExpressionType(DType.Category)], ignoreOrder: true);
        symbol.Seen.Select(type => type with { DType = DType.Int32 }).Distinct().ShouldHaveSingleItem();
    }

    private sealed record RecordingSymbol() : Symbol<int>("recording", arity: 1)
    {
        internal HashSet<ExpressionType> Seen { get; } = [];

        public override bool SupportsLocalPerturbation => true;

        protected override int CreateValue(IRandomNumberGenerator random) => 0;

        protected override bool TryCreateValue(IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out int value)
        {
            value = 0;
            Seen.Add(inputs[0]);
            return true;
        }

        protected override bool TryPerturbValue(int value, IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out int perturbed)
        {
            perturbed = value + 1;
            Seen.Add(inputs[0]);
            return true;
        }

        protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter) => emitter.EmitConstant(1.0);
    }

    private sealed record LatheSymbol() : FunctionSymbol("only_lathe", arity: 3)
    {
        internal ValueArray<string> Categories { get; init; } = ["lathe"];

        internal bool HasOtherwise { get; init; } = true;

        protected override void Emit(IExpressionEmitter emitter)
        {
            for (var i = 0; i < Categories.Count + (HasOtherwise ? 2 : 1); i++)
                emitter.EmitChild(i);

            emitter.EmitSwitch(Categories, HasOtherwise);
        }
    }
}
