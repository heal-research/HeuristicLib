using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Tests.TestSupport;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Categories;

public sealed class CategorySearchTests
{
    private static readonly DataFrame Table = new(
    [
        new CategoricalSeries("machine", ["mill", "press", "mill", "lathe"]),
        new CategoricalSeries("color", ["red", "red", "dark \"blue\"", "red"]),
        new Series<double>("x", [1.0, 2.0, 3.0, 4.0])
    ]);

    private static readonly ColumnSchema Machine = Table.Schema["machine"];
    private static readonly ColumnSchema Color = Table.Schema["color"];

    private static readonly FunctionSymbol Density = Symbols.Constant("density", by: Color, [("red", 7.85), ("dark \"blue\"", 2.7)]);

    private static readonly ExpressionTreeSearchSpace SearchSpace = new(
        inputs: Table.Schema,
        maximumLength: 20,
        symbols:
        [
            .. Symbols.Defaults(Table.Schema),
            Symbols.Parameter("a", by: Machine),
            Density,
            Symbols.Switch(["lathe", "mill"], hasOtherwise: true)
        ]);

    [Fact]
    public void Defaults_AddANumberForEachCategory()
    {
        Symbols.Defaults(Table.Schema).ShouldBe(
            [.. Symbols.DefaultOperations, Symbols.Parameter(by: Machine), Symbols.Parameter(by: Color), Symbols.Variable(["machine", "color", "x"]), Symbols.Parameter()]);
    }

    /// <summary>Every formula of the operators is in the search space, compiles, and can be written as text and read again.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Operators_CreateFormulasOfTheSearchSpace(bool hasGrammar)
    {
        var (number, x) = (new Nonterminal("number"), Variable("x"));
        var searchSpace = hasGrammar
            ? SearchSpace with
            {
                Grammar = new ExpressionGrammar(number, number.ProducesAny(
                    x, number + number, number * number, Parameter("a", by: Machine), Parameter(by: Machine), Parameter(by: Color),
                    Density.Call(Variable("color")), Switch(Variable("machine"), [("lathe", number), ("mill", x)], otherwise: number)))
            }
            : SearchSpace;
        var random = RandomNumberGenerator.Create(seed: 1);
        var names = new HashSet<string>(StringComparer.Ordinal);
        var formatter = new InfixExpressionFormatter();
        for (var i = 0; i < 300; i++)
        {
            var (first, second) = (Create(), Create());
            ExpressionTree[] formulas =
            [
                first,
                SubtreeCrossover.Cross(first, second, random, searchSpace),
                .. SymbolicExpressionMutators.Default.Select(mutator => mutator.MutateCandidate(first, random, searchSpace))
            ];

            foreach (var formula in formulas)
            {
                searchSpace.Contains(formula).ShouldBeTrue();
                formula.Compile(Table.Schema).ResultType.DType.ShouldNotBe(DType.Category);
                InfixExpressionParser.Parse(formatter.Format(formula), searchSpace, NumericLiteralInterpretation.Evolvable).ShouldBe(formula);
                names.UnionWith(formula.TraversePreOrder().Select(node => node.Symbol.Name));
            }
        }

        ((string[])["parameter_by_machine", "parameter_by_color", "a", "density", "switch[\"lathe\", \"mill\", otherwise]"]).ShouldBeSubsetOf(names);

        ExpressionTree Create() => new ProbabilisticTreeCreator().CreateCandidate(random, searchSpace);
    }

    [Fact]
    public void Drafts_FindTheDeclarationsOfTheSearchSpace()
    {
        var formula = Parameter("a", by: Machine, start: 2.0) * Variable("x") + Parameter("a", by: Machine, start: 2.0) + Parameter(by: Machine, start: 1.0);

        var tree = formula.Build(SearchSpace);

        tree.GetParameter<double>("a[mill]").Value.ShouldBe(2.0);
        tree.GetParameters().Count.ShouldBe(6);
        tree.WithParameter("a[mill]", 5.0).EvaluateNumbers(Table).ShouldBe([11.0, 7.0, 21.0, 11.0]);
    }

    // Both functions have the right names and numbers, but give the lathe the number of the mill.
    [Theory]
    [InlineData("a")]
    [InlineData(null)]
    public void Drafts_DoNotAcceptAnotherCalculationOfTheSameName(string? name)
    {
        var column = new ColumnSchema("machine", ["lathe", "mill"]);
        var draft = name is null ? Parameter(by: column, start: [("lathe", 1.0), ("mill", 2.0)]) : Parameter(name, by: column, start: [("lathe", 1.0), ("mill", 2.0)]);
        var swapped = Symbols.Define(
            name ?? "parameter_by_machine",
            category => Switch(category, ("mill", Parameter("lathe", 1.0)), ("lathe", Parameter("mill", 2.0))),
            sharesParameters: name is not null);
        var bounded = name is null
            ? Symbols.Parameter(by: column, Symbols.Parameter(0.0, minimum: 0.0, maximum: 5.0))
            : Symbols.Parameter(name, by: column, Symbols.Parameter(0.0, minimum: 0.0, maximum: 5.0));

        draft.TryBuild(CreateSpace(swapped), out _).ShouldBeFalse();
        Should.Throw<ArgumentException>(() => CreateSpace(swapped, CreateGrammar())).Message.ShouldContain("do not include");
        draft.Build(CreateSpace(bounded)).Root.Symbol.ShouldBe(bounded);
        CreateSpace(bounded, CreateGrammar()).Contains(draft.Build(CreateSpace(bounded))).ShouldBeTrue();

        ExpressionTreeSearchSpace CreateSpace(FunctionSymbol function, ExpressionGrammar? grammar = null) =>
            new(inputs: new DataSchema([column]), symbols: [function, Symbols.Variable(["machine"])], grammar: grammar);

        ExpressionGrammar CreateGrammar()
        {
            var start = new Nonterminal("start");
            return new ExpressionGrammar(start, start.ProducesAny(draft));
        }
    }

    [Fact]
    public void OneNameForTwoColumns_IsAConflict()
    {
        const string message = "Two different functions with shared parameters have the name 'a': one has 'a[lathe]' and one has 'a[dark \"blue\"]'.";

        Should.Throw<InvalidOperationException>(() => (Parameter("a", by: Machine, start: 1.0) + Parameter("a", by: Color, start: 2.0)).Build()).Message.ShouldContain(message);
        Should.Throw<ArgumentException>(() => new ExpressionTreeSearchSpace(
            inputs: Table.Schema, symbols: [Symbols.Parameter("a", by: Machine), Symbols.Parameter("a", by: Color), Symbols.Variable(["machine", "color"])])).Message.ShouldContain(message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ASearch_FindsASlopeForEachCategory(bool isShared)
    {
        var random = RandomNumberGenerator.Create(seed: 2);
        double[] slopes = [2.0, -1.0, 0.5];
        int[] machines = [.. Enumerable.Range(0, 90).Select(_ => random.NextInt(3))];
        double[] x = [.. machines.Select(_ => random.NextDouble() * 4.0)];
        var data = new RegressionData(
            new DataFrame([new CategoricalSeries("machine", machines.Select(position => Machine.Categories[position])), new Series<double>("x", x)]),
            new Series<double>("y", machines.Zip(x, (position, value) => (slopes[position] * value) + 3.0)));
        IReadOnlyList<Symbol> symbols = isShared
            ? [Symbols.Addition, Symbols.Multiplication, Symbols.Parameter("slope", by: Machine), Symbols.Variable(["machine", "x"]), Symbols.Parameter()]
            : Symbols.Defaults(data.Inputs.Schema);
        var searchSpace = new ExpressionTreeSearchSpace(inputs: data.Inputs.Schema, maximumLength: 9, maximumDepth: 4, symbols: [.. symbols]);
        var problem = new SymbolicRegressionProblem(data, searchSpace);
        var algorithm = GeneticAlgorithm.Create(
            new RampedHalfAndHalfTreeCreator(),
            new SubtreeCrossover(),
            ChoosePerItemOperator.Create(SymbolicExpressionMutators.Default),
            selector: TournamentSelector.For(problem, tournamentSize: 3),
            populationSize: 200,
            maximumGenerations: 30,
            mutationRate: 0.3) with
        {
            Refiner = new NumericParameterFittingRefiner().AppliedAtRate(0.25)
        };

        var first = await Run();
        var second = await Run();

        first.Select(result => result.Error).Where(double.IsFinite).Min().ShouldBeLessThan(1e-10);
        first.ShouldAllBe(result => searchSpace.Contains(result.Formula));
        second.ShouldBe(first);

        async Task<(ExpressionTree Formula, double Error)[]> Run()
        {
            var state = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);
            return [.. state.Population.EvaluatedCandidates.Select(candidate => (candidate.Candidate, candidate.ObjectiveVector[0]))];
        }
    }
}
