using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Mutators;

public sealed class SubtreeInsertionMutatorTests
{
    private const int MaximumOperationCount = 200;

    private static readonly ExpressionTreeSearchSpace Plain = new(15, 6, [Symbols.Addition, Symbols.Logarithm, Symbols.Variable(["x", "y"]), Symbols.Parameter("a", 1.0), Symbols.Parameter(2.0)]);

    // The chosen part must appear once below the new operation, with the values of its parameters.
    [Fact]
    public void ThePart_StaysAsItIsBelowANewOperation()
    {
        var parent = (Log(Variable("x")) + Parameter("a", 7.0) + Parameter(5.0)).Build(Plain);
        var random = RandomNumberGenerator.Create(1);
        foreach (var point in parent.RootPoint.TraversePreOrder())
        {
            for (var i = 0; i < 100; i++)
            {
                var child = SubtreeInsertionMutator.Mutate(parent, random, Plain, new Fixed(point.GetPosition()));

                Plain.Contains(child).ShouldBeTrue();
                child.Length.ShouldBeGreaterThan(parent.Length);
                var inserted = point.Rebind(child);
                inserted.Node.Arity.ShouldBeGreaterThan(0);
                inserted.TraverseChildren().ShouldContain(candidate => candidate.ToExpression().Equals(point.ToExpression()));
                child.GetParameter("a").Number.ShouldBe(7.0);
                // Everything else stays.
                child.Replace(inserted, point).ShouldBe(parent);
            }
        }
    }

    // The grammar only has both operations together.
    [Fact]
    public void IfOneOperationDoesNotFit_ItUsesMore()
    {
        var model = new Nonterminal("model");
        var grammar = new ExpressionGrammar(model, model.ProducesAny(Variable("x"), Sin(Cos(model))));
        var searchSpace = new ExpressionTreeSearchSpace(9, 9, grammar: grammar);

        SubtreeInsertionMutator.Mutate(Variable("x").Build(), RandomNumberGenerator.Create(1), searchSpace).ToInfixString().ShouldBe("sin(cos(x))");
    }

    // The draw alone would take the heavy alternative, which has no place for the part.
    [Fact]
    public void ThePart_DecidesAboutTheProduction()
    {
        var model = new Nonterminal("model");
        var grammar = new ExpressionGrammar(model,
            [model.Produces(Variable("x")), model.Produces(Variable("y") + Variable("y"), weight: 1e9), model.Produces(Variable("z") + Variable("x"))]);

        SubtreeInsertionMutator.Mutate(Variable("x").Build(), RandomNumberGenerator.Create(1), new ExpressionTreeSearchSpace(grammar: grammar)).ToInfixString().ShouldBe("(z + x)");
    }

    // length: no room for another node; depth: no room for another level; grammar: nothing stands above a variable
    [Theory]
    [InlineData(3, 9, true)]
    [InlineData(9, 2, true)]
    [InlineData(4, 3, false)]
    public void WithoutRoom_TheParentIsReturned(int maximumLength, int maximumDepth, bool isUnchanged)
    {
        var searchSpace = new ExpressionTreeSearchSpace(maximumLength, maximumDepth, [Symbols.Addition, Symbols.Logarithm, Symbols.Variable(["x"])]);
        var parent = (Variable("x") + Variable("x")).Build();

        ReferenceEquals(SubtreeInsertionMutator.Mutate(parent, RandomNumberGenerator.Create(1), searchSpace), parent).ShouldBe(isUnchanged);
    }

    [Fact]
    public void WithoutAnOperationThatFits_TheParentIsReturned()
    {
        var model = new Nonterminal("model");
        var searchSpace = new ExpressionTreeSearchSpace(grammar: new ExpressionGrammar(model, model.ProducesAny(Variable("x"), Log(Variable("y")))));
        var parent = Variable("x").Build();

        SubtreeInsertionMutator.Mutate(parent, RandomNumberGenerator.Create(1), searchSpace).ShouldBeSameAs(parent);
    }

    public static TheoryData<ExpressionTreeSearchSpace, string> SpacesWithoutADepthLimit => new()
    {
        { new ExpressionTreeSearchSpace(25, int.MaxValue, grammar: new ExpressionGrammar(new Nonterminal("model"), new Nonterminal("model").ProducesAny(Variable("x"), Log(Variable("x"))))), "log(x)" },
        { new ExpressionTreeSearchSpace(2, int.MaxValue, grammar: new ExpressionGrammar(new Nonterminal("model"), [new Nonterminal("model").Produces(Variable("x"))])), "x" },
        { new ExpressionTreeSearchSpace(int.MaxValue, int.MaxValue, [Symbols.Variable(["x", "y"])]), "x" }
    };

    // Nothing can stand above these parts, so no number of levels helps. Trying all of them would take hours.
    [Theory(Timeout = 20_000)]
    [MemberData(nameof(SpacesWithoutADepthLimit))]
    public async Task WithoutADepthLimit_ItEndsAtOnce(ExpressionTreeSearchSpace searchSpace, string formula)
    {
        var parent = InfixExpressionParser.Parse(formula);

        var child = await Task.Run(() => SubtreeInsertionMutator.Mutate(parent, RandomNumberGenerator.Create(1), searchSpace), TestContext.Current.CancellationToken);

        child.ShouldBeSameAs(parent);
    }

    [Fact]
    public void TheNewOperation_HasTheShareOfItsWeight()
    {
        var model = new Nonterminal("model");

        GetShares([model.Produces(Variable("x")), model.Produces(Variable("x") + Variable("y"), 99), model.Produces(Variable("z") + Variable("x"))])["(x + y)"]
            .ShouldBe(0.99, 0.01);
    }

    public static TheoryData<ExpressionDraft, ExpressionDraft, ExpressionDraft> OperationsWithData
    {
        get
        {
            var scale = Symbols.Define("scale", t => t * Parameter(Symbols.Parameter(new UniformDoubleDistribution(0.0, 1.0))));
            return new()
            {
                { Variable("x"), Apply(Symbols.Element, new Index(0), Variable("w")), Apply(Symbols.Element, new Index(1), Variable("x")) },
                { Variable("x"), Apply(scale, Variable("w")), Apply(scale, Variable("x")) }
            };
        }
    }

    // The symbol alone does not say which element or which start the production has.
    [Theory]
    [MemberData(nameof(OperationsWithData))]
    public void AHeavyProductionWithoutAPlaceForThePart_DoesNotHideOneWithData(ExpressionDraft part, ExpressionDraft heavy, ExpressionDraft fitting)
    {
        var model = new Nonterminal("model");
        var inputs = new DataSchema([new("x", DType.Float64, [2]), new("w", DType.Float64, [2])]);
        var searchSpace = new ExpressionTreeSearchSpace(2, 2, inputs: inputs, grammar: new ExpressionGrammar(model, [model.Produces(part), model.Produces(heavy, 1e9), model.Produces(fitting)]));
        var parent = part.Build();

        for (var seed = 0; seed < 100; seed++)
            SubtreeInsertionMutator.Mutate(parent, RandomNumberGenerator.Create(seed), searchSpace).Root.GetChild(0).ShouldBe(parent.Root);
    }

    // The heaviest production has no place for the part. Then the others decide by their weights, as if it did not exist.
    [Fact]
    public void AHeavyProductionWithoutAPlaceForThePart_ChangesNoShareOfTheOthers()
    {
        var model = new Nonterminal("model");
        var shares = GetShares(
            [model.Produces(Variable("x")), model.Produces(Variable("y") + Variable("y"), 900), model.Produces(Variable("x") + Variable("y"), 90), model.Produces(Variable("z") + Variable("x"), 10)]);

        shares.Keys.Order().ShouldBe(["(x + y)", "(z + x)"]);
        shares["(x + y)"].ShouldBe(0.9, 0.01);
    }

    // No operation has a place for the part, so the mutation tries as many as it may.
    [Fact]
    public void WithoutAGrammar_TheNumberOfOperationsIsLimited()
    {
        var others = Enumerable.Range(0, 300).Select(i => (Symbol)Symbols.Define($"f{i}", t => t));
        var searchSpace = new ExpressionTreeSearchSpace(2, 2, [.. others, Symbols.Variable(["x"])], rules: [new CountingRule(HasPlaceForThePart: false)]);
        var parent = Variable("x").Build();
        CountingRule.ExpansionCount = 0;

        SubtreeInsertionMutator.Mutate(parent, RandomNumberGenerator.Create(1), searchSpace).ShouldBeSameAs(parent);

        CountingRule.ExpansionCount.ShouldBe(MaximumOperationCount);
    }

    // Each of the many children of the only operation is a place for another operation, and none of them has the part.
    [Fact]
    public void WithAGrammar_TheNumberOfOperationsIsLimited()
    {
        const int childCount = 301;
        var (model, other) = (new Nonterminal("model"), new Nonterminal("other"));
        var wide = Symbols.Define("wide", childCount, arguments => arguments[0]);
        var searchSpace = new ExpressionTreeSearchSpace(
            2 * childCount + 1, 3, rules: [new CountingRule(HasPlaceForThePart: true)],
            grammar: new ExpressionGrammar(model, [model.Produces(Variable("x")), model.Produces(Apply(wide, [.. Enumerable.Repeat<ExpressionDraft>(other, childCount)])), other.Produces(Sin(Variable("y")))]));
        var parent = Variable("x").Build();
        CountingRule.ExpansionCount = 0;

        SubtreeInsertionMutator.Mutate(parent, RandomNumberGenerator.Create(1), searchSpace).ShouldBeSameAs(parent);

        // The function itself is one operation for each of the two numbers of levels.
        CountingRule.ExpansionCount.ShouldBe(MaximumOperationCount - 2);
    }

    // The only operation draws its own data, so nobody knows before the attempts that the rule always forbids it.
    [Fact]
    public void AForbiddenOperationWithData_IsNotTriedAgainForEveryLevel()
    {
        var inputs = new DataSchema([new("v", DType.Float64, [2])]);
        var searchSpace = new ExpressionTreeSearchSpace(250, 250, [Symbols.Element, Symbols.Variable(["v"])], inputs, rules: [new NoElement()]);
        var parent = Variable("v").Build();
        NoElement.ExpansionCount = 0;

        SubtreeInsertionMutator.Mutate(parent, RandomNumberGenerator.Create(1), searchSpace).ShouldBeSameAs(parent);

        NoElement.ExpansionCount.ShouldBeInRange(1, 100);
    }

    /// <summary>Counts what stands directly below the root, and can forbid it.</summary>
    private sealed record CountingRule(bool HasPlaceForThePart) : ExpressionRule
    {
        [ThreadStatic]
        internal static int ExpansionCount;

        public override string Description => "counts";

        public override bool IsSatisfiedBy(ExpressionTree tree) => HasPlaceForThePart || tree.Length == 1;

        protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
        {
            if (root.TraverseChildren().All(child => child.Symbol is null))
                return false;

            ExpansionCount++;
            return !HasPlaceForThePart;
        }
    }

    private sealed record NoElement : ExpressionRule
    {
        [ThreadStatic]
        internal static int ExpansionCount;

        public override string Description => "no element";

        public override bool IsSatisfiedBy(ExpressionTree tree) => tree.TraversePreOrder().All(node => node.Symbol != Symbols.Element);

        protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
        {
            if (root.Symbol != Symbols.Element)
                return false;

            ExpansionCount++;
            return true;
        }
    }

    private static Dictionary<string, double> GetShares(Production[] productions)
    {
        const int count = 10_000;
        var searchSpace = new ExpressionTreeSearchSpace(3, 2, grammar: new ExpressionGrammar(productions[0].Head, productions));
        var random = RandomNumberGenerator.Create(1);
        var parent = Variable("x").Build();
        return Enumerable.Range(0, count)
            .CountBy(_ => SubtreeInsertionMutator.Mutate(parent, random, searchSpace).ToInfixString())
            .ToDictionary(entry => entry.Key, entry => (double)entry.Value / count);
    }

    private sealed record Fixed(int Position) : IExpressionPointSelector
    {
        public int Select(IRandomNumberGenerator random, IReadOnlyList<ExpressionPoint> candidates, ExpressionPoint? destination) => Position;
    }
}
