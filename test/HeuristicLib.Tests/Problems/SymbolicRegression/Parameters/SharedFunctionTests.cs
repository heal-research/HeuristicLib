using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Tests.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Parameters;

/// <summary>Checks functions whose occurrences share their parameters, against what an ordinary shared parameter does.</summary>
public sealed class SharedFunctionTests
{
    private static readonly ExpressionDraft X = Variable("x");
    private static readonly ExpressionDraft Y = Variable("y");

    private static readonly FunctionSymbol Line =
        Symbols.Define("line", x => Parameter("slope", 2.0) * x + Parameter("offset", 1.0), sharesParameters: true);

    private static readonly FunctionSymbol DrawnLine = Symbols.Define(
        "drawn", x => Parameter(Symbols.Parameter("slope", new UniformDoubleDistribution(40.0, 50.0))) * x, sharesParameters: true);

    private static readonly ExpressionTreeSearchSpace SearchSpace =
        new(15, 5, [Symbols.Addition, Symbols.Multiplication, Line, DrawnLine, Symbols.Parameter("k", 3.0), Symbols.Variable(["x", "y"])]);

    [Fact]
    public void AllOccurrences_UseTheParametersOfTheExpression()
    {
        var expression = (Line.Call(X) * Line.Call(Y)).Build();

        var edited = expression.WithParameter("line[slope]", 10.0);

        expression.GetParameters().Select(parameter => parameter.Name).ShouldBe(["line[slope]", "line[offset]"]);
        expression.RootPoint.Child(1).GetParameter("line[offset]").ShouldBe(expression.GetParameter("line[offset]"));
        expression.RootPoint.Child(1).GetParameters().ShouldBe(expression.GetParameters());
        expression.EvaluateRow(("x", 3.0), ("y", 5.0)).ShouldBe(7.0 * 11.0);
        edited.EvaluateRow(("x", 3.0), ("y", 5.0)).ShouldBe(31.0 * 51.0);
        edited.ShouldNotBe(expression);
        edited.WithParameter("line[slope]", 2.0).ShouldBe(expression);
    }

    [Fact]
    public void Replace_KeepsTheValuesWhileAnotherOccurrenceStays()
    {
        var recipient = (Line.Call(X) + Y).Build();
        var donor = Line.Call(Y).Build().WithParameter("line[slope]", 9.0);

        var withStayingUse = recipient.Replace(recipient.RootPoint.Child(1), donor);
        var withoutStayingUse = recipient.Replace(recipient.RootPoint.Child(0), donor);

        withStayingUse.ShouldBe((Line.Call(X) + Line.Call(Y)).Build());
        withoutStayingUse.GetParameter<double>("line[slope]").Value.ShouldBe(9.0);
        Line.Call(X + X).Build().RootPoint.Child(0).Child(0).ReplaceWith(donor).GetParameter<double>("line[slope]").Value.ShouldBe(2.0);
        recipient.RootPoint.Child(1).ReplaceWith(X.Build()).ShouldBe((Line.Call(X) + X).Build());
        recipient.RootPoint.Child(0).ReplaceWith(X.Build()).GetParameters().ShouldBeEmpty();
    }

    [Fact]
    public void Replace_KeepsTheValuesInADeepFormula()
    {
        var root = Enumerable.Range(0, 5_000).Aggregate(Line.Call(X).Build().Root, (inner, _) => Symbols.Sine.CreateNode(inner));
        var deep = ExpressionTree.FromNode(root, RandomNumberGenerator.Create(0)).WithParameter("line[slope]", 9.0);
        var recipient = (Y + Line.Call(Y)).Build();

        var edited = recipient.Replace(recipient.RootPoint.Child(0), deep);

        deep.GetParameter<double>("line[slope]").Value.ShouldBe(9.0);
        edited.GetParameter<double>("line[slope]").Value.ShouldBe(2.0);
    }

    [Fact]
    public void AnotherFunctionWithTheSameParameter_IsAConflict()
    {
        var otherStart = Symbols.Define("line", x => Parameter("slope", 3.0) * x, sharesParameters: true);
        var otherFormula = Symbols.Define("line", x => Parameter("slope", 2.0) - x, sharesParameters: true);
        var otherName = Symbols.Define("line", x => Parameter("factor", 2.0) * x, sharesParameters: true);

        Should.Throw<InvalidOperationException>(() => (Line.Call(X) + otherStart.Call(X)).Build()).Message
            .ShouldStartWith("The functions that share the parameter 'line[slope]' differ, for example in their formula or their list of categories.");
        Should.Throw<ArgumentException>(() => Combine(Line, otherStart)).Message.ShouldStartWith("The declarations of the parameter 'line[slope]' differ in their start: 2 and 3.");
        Should.Throw<ArgumentException>(() => Combine(Line, otherFormula)).Message.ShouldStartWith("The parameter 'line[slope]' belongs to two different functions.");
        Should.Throw<ArgumentException>(() => Combine(Line, otherName)).Message
            .ShouldStartWith("Two different functions with shared parameters have the name 'line': one has 'line[slope]' and one has 'line[factor]'.");
        var recipient = (Line.Call(X) + X).Build();
        Should.Throw<ArgumentException>(() => recipient.Replace(recipient.RootPoint.Child(1), otherFormula.Call(X).Build()));
        var start = new Nonterminal("start");
        Should.Throw<ArgumentException>(() => new ExpressionGrammar(start, start.ProducesAny(Line.Call(X), otherStart.Call(X)))).Message
            .ShouldContain("The functions that share the parameter 'line[slope]' differ, for example in their formula or their list of categories.");

        static ExpressionTreeSearchSpace Combine(FunctionSymbol first, FunctionSymbol second) => new(5, 3, [first, second, Symbols.Variable(["x"])]);
    }

    [Fact]
    public void ADefinition_RejectsWhatItCannotShare()
    {
        var ownParameter = Symbols.Define("scale", x => Parameter(1.0) * x);

        Should.Throw<ArgumentException>(() => Symbols.Define("f", x => Parameter(1.0) * x, sharesParameters: true)).Message
            .ShouldContain("A parameter without a name cannot be shared.");
        Should.Throw<ArgumentException>(() => Symbols.Define("f", x => ownParameter.Call(x), sharesParameters: true)).Message
            .ShouldContain("It shares its parameters, but calls 'scale', which has its own.");
        Should.Throw<ArgumentException>(() => Symbols.Define("f", x => Line.Call(x))).Message
            .ShouldContain("It calls 'line', whose parameters all of its occurrences share.");
        Symbols.Define("f", x => x + x, sharesParameters: true).ShouldBe(Symbols.Define("f", x => x + x));
    }

    [Theory]
    [InlineData(InfixConstantNotation.MarkAll, "(line(x, param(`line[slope]`, 9), param(`line[offset]`, 1)) + line(y, param(`line[slope]`, 9), param(`line[offset]`, 1)))")]
    [InlineData(InfixConstantNotation.NumericLiterals, "(line(x, 9, 1) + line(y, 9, 1))")]
    public void Text_ContainsTheValuesAtEveryOccurrence(InfixConstantNotation notation, string expected)
    {
        var expression = (Line.Call(X) + Line.Call(Y)).Build(SearchSpace).WithParameter("line[slope]", 9.0);

        var text = expression.ToInfixString(notation);

        text.ShouldBe(expected);
        InfixExpressionParser.Parse(text, SearchSpace).ShouldBe(expression);
        Should.Throw<Exception>(() => InfixExpressionParser.Parse(text.Replace("y, 9", "y, 8").Replace("y, param(`line[slope]`, 9", "y, param(`line[slope]`, 8"), SearchSpace))
            .Message.ShouldContain("line[slope]");
    }

    // y = (2 x + 3) (2 y + 3) has an exact solution only if both occurrences use the same numbers.
    [Fact]
    public void Fitting_ChangesTheParametersOfAllOccurrences()
    {
        double[] x = [0.0, 1.0, 2.0, 5.0, -3.0];
        double[] y = [1.0, 3.0, 0.0, 2.0, 1.0];
        var data = new RegressionData(
            new DataFrame([new Series<double>("x", x), new Series<double>("y", y)]),
            new Series<double>("target", x.Zip(y, (a, b) => (2.0 * a + 3.0) * (2.0 * b + 3.0))));
        var expression = (Line.Call(X) * Line.Call(Y)).Build().WithParameter("line[slope]", 1.5);

        NumericParameterFitter.TryFit(expression, data, 100, out var fitted, TestContext.Current.CancellationToken).ShouldBeTrue();

        fitted.GetParameters<double>().Count.ShouldBe(2);
        fitted.GetParameter<double>("line[slope]").Value.ShouldBe(2.0, 1e-6);
        fitted.GetParameter<double>("line[offset]").Value.ShouldBe(3.0, 1e-6);
    }

    [Fact]
    public void Perturbation_TreatsAllOccurrencesAsOneTarget()
    {
        var expression = (Line.Call(X) + Line.Call(Y)).Build();

        var targets = expression.FindLocallyPerturbablePoints().Where(point => point.Node.Symbol is FunctionSymbol).ToArray();
        var mutated = LocalPerturbationMutator.Mutate(
            expression, RandomNumberGenerator.Create(3), [expression.RootPoint.Child(0), expression.RootPoint.Child(1)], SearchSpace);

        targets.ShouldHaveSingleItem().Node.ShouldBe(expression.Root.GetChild(0));
        mutated.ShouldBe(LocalPerturbationMutator.Mutate(expression, RandomNumberGenerator.Create(3), targets, SearchSpace));
        mutated.GetParameter("line[slope]").Number.ShouldNotBe(2.0);
        mutated.GetParameter("line[offset]").Number.ShouldNotBe(1.0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Operators_KeepOneValueForEachParameter(bool hasGrammar)
    {
        var any = new Nonterminal("any");
        var searchSpace = hasGrammar
            ? SearchSpace with { Grammar = new ExpressionGrammar(any, any.ProducesAny(X, Y, any + any, any * any, Line.Call(any), DrawnLine.Call(any))) }
            : SearchSpace;
        var random = RandomNumberGenerator.Create(11);
        ISubtreeCreator[] creators = [new GrowTreeCreator(), new FullTreeCreator(), new BalancedTreeCreator(), new ProbabilisticTreeCreator()];
        var formulas = creators.OfType<SingleCandidateCreator<ExpressionTree, ExpressionTreeSearchSpace>>()
            .SelectMany(creator => Enumerable.Range(0, 50).Select(_ => creator.CreateCandidate(random, searchSpace)))
            .ToArray();

        foreach (var formula in formulas)
        {
            Check(formula);
            var other = formulas[random.NextInt(formulas.Length)];
            Check(new SubtreeCrossover().CrossParents(new Parents<ExpressionTree>(formula, other), random, searchSpace));
            foreach (var mutator in SymbolicExpressionMutators.Default)
                Check(mutator.MutateCandidate(formula, random, searchSpace));
        }

        // Without several occurrences, the checks above would say little.
        formulas.Count(formula => formula.TraversePreOrder().Count(node => node.Symbol.Equals(DrawnLine)) > 1).ShouldBeGreaterThan(20);

        void Check(ExpressionTree tree)
        {
            searchSpace.Contains(tree).ShouldBeTrue();
            var names = tree.GetParameters().Select(parameter => parameter.Name!).ToArray();
            names.ShouldBeUnique();
            var symbols = tree.TraversePreOrder().Select(node => node.Symbol).ToArray();
            names.Contains("line[slope]").ShouldBe(symbols.Contains(Line));
            names.Contains("line[offset]").ShouldBe(symbols.Contains(Line));
            names.Contains("drawn[slope]").ShouldBe(symbols.Contains(DrawnLine));
            InfixExpressionParser.Parse(tree.ToInfixString(InfixConstantNotation.MarkAll), searchSpace).ShouldBe(tree);
            double.IsFinite(tree.EvaluateRow(("x", 0.5), ("y", -0.5))).ShouldBeTrue();
        }
    }

    [Fact]
    public void Creation_StartsAsDeclared_AndAnInsertedPartTakesTheValuesOfTheFormula()
    {
        var searchSpace = new ExpressionTreeSearchSpace(20, 8, [Symbols.Addition, DrawnLine, Symbols.Variable(["x"])]);
        var parent = (DrawnLine.Call(X) + X).Build(new SequenceRandomNumberGenerator(0.5)).WithParameter("drawn[slope]", 7.0);
        var random = RandomNumberGenerator.Create(5);

        foreach (var _ in Enumerable.Range(0, 50))
        {
            var created = GrowTreeCreator.Create(random, searchSpace);
            if (created.TryGetParameter("drawn[slope]", out var slope))
                slope.Number.ShouldBeInRange(40.0, 50.0);

            var placement = searchSpace.GetPlacement(parent.RootPoint.Child(1));
            new GrowTreeCreator().TryCreateSubtree(random, placement, out var subtree).ShouldBeTrue();
            placement.TryReplace(subtree, out var child).ShouldBeTrue();
            child.GetParameter("drawn[slope]").Number.ShouldBe(7.0);
        }
    }

    [Fact]
    public void Repair_AddsAndKeepsTheParameters()
    {
        var onlyLine = new ExpressionTreeSearchSpace(5, 3, [Line, Symbols.Variable(["x"])]);

        onlyLine.TryRepair(Sin(X).Build(), out var replaced).ShouldBeTrue();
        onlyLine.TryRepair(Line.Call(Sin(Line.Call(X))).Build().WithParameter("line[slope]", 9.0), out var kept).ShouldBeTrue();

        onlyLine.Contains(replaced).ShouldBeTrue();
        kept.GetParameter("line[slope]").Number.ShouldBe(9.0);
    }

    [Fact]
    public void ARule_CanLimitTheOccurrences()
    {
        var searchSpace = SearchSpace with { Rules = [Line.AtMost(1)] };

        searchSpace.Contains((Line.Call(X) + X).Build()).ShouldBeTrue();
        searchSpace.Contains((Line.Call(X) + Line.Call(Y)).Build()).ShouldBeFalse();
    }
}
