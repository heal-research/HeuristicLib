using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Tests random expansions whose caller decides whether a step leads anywhere.</summary>
public sealed class ContinuedExpansionTests
{
    private static readonly Nonterminal Model = new("model");

    private static readonly VariableSymbol Variables = Symbols.Variable(["x", "y", "z"]);

    private static readonly ExpressionTreeSearchSpace Plain = new(9, 4, [Symbols.Addition, Symbols.Sine, Symbols.Cosine, Variables]);

    // Two products are possible above the position, and each of them has two functions for it.
    private static readonly ExpressionTreeSearchSpace Products = CreateProducts();

    public static TheoryData<ExpressionTreeSearchSpace> Spaces => [Plain, Products, Plain with { Rules = [Symbols.Sine.NoNesting()] }];

    // The right factor fits to both products, so only the decision above it says what the left one can be.
    [Fact]
    public void EachAlternative_IsOfferedOnceWithTheDecisionAboveIt()
    {
        var factor = new Nonterminal("factor");
        var builder = new ExpressionTreeSearchSpace(grammar: new ExpressionGrammar(Model,
            [.. Model.ProducesAny(Variable("x") * factor, Variable("y") * factor), .. factor.ProducesAny(Sin(Variable("z")), Cos(Variable("z")))])).GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, Symbols.Multiplication).ShouldBeTrue();
        var (left, right) = (builder.Root.Child(0), builder.Root.Child(1));
        var before = Describe(builder);
        var seen = new List<string>();

        builder.TryExpand(right, RandomNumberGenerator.Create(1), tryContinue: () =>
        {
            seen.Add($"{GetNames(builder, left)} {right.Symbol!.Name}");
            return false;
        }).ShouldBeFalse();

        seen.Order(StringComparer.Ordinal).ShouldBe(["x cos", "x sin", "y cos", "y sin"]);
        Describe(builder).ShouldBe(before);
    }

    // The heavy product never has a place for z, so its decision is taken back.
    [Fact]
    public void AnotherDecisionForAnAncestor_CanSucceed()
    {
        var part = Variable("z").Build();
        for (var seed = 0; seed < 20; seed++)
        {
            var builder = Products.GetRootPlacement().CreateBuilder();
            builder.TryExpand(builder.Root, Symbols.Multiplication).ShouldBeTrue();
            var (left, right) = (builder.Root.Child(0), builder.Root.Child(1));
            var before = Describe(builder);

            builder.TryExpand(right, RandomNumberGenerator.Create(seed), tryContinue: () => builder.TryAttach(right.Child(0), part)).ShouldBeTrue();

            GetNames(builder, left).ShouldBe("y");
            builder.Pending.ShouldBe([left]);

            // The part is a step of its own. The one before it also takes the decision for the product back.
            builder.TryUndo().ShouldBeTrue();
            right.Symbol.ShouldNotBeNull();
            builder.TryUndo().ShouldBeTrue();
            Describe(builder).ShouldBe(before);

            builder.TryUndo().ShouldBeTrue();
            builder.TryUndo().ShouldBeFalse();
            Describe(builder).ShouldBe(Describe(Products.GetRootPlacement().CreateBuilder()));
        }
    }

    [Theory]
    [MemberData(nameof(Spaces))]
    public void AnUndoOfTheStepItself_IsAnError(ExpressionTreeSearchSpace searchSpace)
    {
        var (builder, before) = CreateStarted(searchSpace);

        Should.Throw<InvalidOperationException>(() => builder.TryExpand(builder.Pending[1], RandomNumberGenerator.Create(1), ExpansionPreference.Operation, tryContinue: () =>
        {
            // The first one is a step of the caller.
            builder.TryExpand(builder.Pending[^1], RandomNumberGenerator.Create(1)).ShouldBeTrue();
            builder.TryUndo().ShouldBeTrue();
            return builder.TryUndo();
        })).Message.ShouldContain("'tryContinue'");

        Describe(builder).ShouldBe(before);
        builder.TryUndo().ShouldBeTrue();
        builder.Pending.ShouldBe([builder.Root]);
    }

    [Theory]
    [MemberData(nameof(Spaces))]
    public void AnException_TakesEverythingBack(ExpressionTreeSearchSpace searchSpace)
    {
        var (builder, before) = CreateStarted(searchSpace);

        Should.Throw<NotSupportedException>(() => builder.TryExpand(builder.Pending[1], RandomNumberGenerator.Create(1), ExpansionPreference.Operation, tryContinue: () =>
            builder.TryExpand(builder.Pending[^1], RandomNumberGenerator.Create(1), tryContinue: () => throw new NotSupportedException())));

        Describe(builder).ShouldBe(before);
        builder.TryUndo().ShouldBeTrue();
        builder.Pending.ShouldBe([builder.Root]);
    }

    // Different elements are different parts, so a symbol with data gets another chance.
    [Fact]
    public void WithoutAGrammar_EverySymbolAndVariableIsAnAlternative()
    {
        var inputs = new DataSchema([new("x"), new("y"), new("v", DType.Float64, [8])]);
        var builder = new ExpressionTreeSearchSpace(5, 3, [Symbols.Addition, Symbols.Sine, Symbols.Variable(["x", "y"]), Symbols.Variable(["v"]), Symbols.Element], inputs)
            .ForResult(new ExpressionType()).GetRootPlacement().CreateBuilder();
        var seen = new List<string>();

        builder.TryExpand(builder.Root, RandomNumberGenerator.Create(1), tryContinue: () =>
        {
            seen.Add(builder.Root.TryGetValue<string>(out var name) ? name : builder.Root.Symbol!.Name);
            return false;
        }).ShouldBeFalse();

        seen.CountBy(name => name).ToDictionary().ShouldBe(
            new Dictionary<string, int> { [Symbols.Addition.Name] = 1, [Symbols.Sine.Name] = 1, ["x"] = 1, ["y"] = 1, [Symbols.Element.Name] = 2 }, ignoreOrder: true);
        builder.Pending.ShouldBe([builder.Root]);
    }

    // A symbol that the search space lists twice has both weights, but is only one alternative.
    [Fact]
    public void ARepeatedSymbol_IsOneAlternative()
    {
        var builder = new ExpressionTreeSearchSpace(2, 2, [Symbols.Sine, Symbols.Sine, Symbols.Cosine, Variables]).GetRootPlacement().CreateBuilder();
        var seen = new List<Symbol>();

        builder.TryExpand(builder.Root, RandomNumberGenerator.Create(1), allowedSymbols: [Symbols.Sine, Symbols.Cosine], tryContinue: () =>
        {
            seen.Add(builder.Root.Symbol!);
            return false;
        }).ShouldBeFalse();

        seen.ShouldBe([Symbols.Sine, Symbols.Cosine], ignoreOrder: true);
    }

    // The heaviest symbol leads nowhere. Then the others decide by their weights, as if it did not exist.
    [Fact]
    public void AnAlternativeThatLeadsNowhere_ChangesNoShareOfTheOthers()
    {
        const int count = 10_000;
        var placement = new ExpressionTreeSearchSpace(2, 2, [(Symbols.Sine, 900.0), (Symbols.Cosine, 90.0), (Symbols.Logarithm, 10.0), (Variables, 1.0)]).GetRootPlacement();
        var random = RandomNumberGenerator.Create(1);
        var cosineCount = 0;
        for (var i = 0; i < count; i++)
        {
            var builder = placement.CreateBuilder();
            builder.TryExpand(builder.Root, random, ExpansionPreference.Operation, tryContinue: () => builder.Root.Symbol != Symbols.Sine).ShouldBeTrue();
            cosineCount += builder.Root.Symbol == Symbols.Cosine ? 1 : 0;
        }

        ((double)cosineCount / count).ShouldBe(0.9, 0.01);
    }

    [Theory]
    [MemberData(nameof(Spaces))]
    public void ACallerWhoAlwaysGoesOn_ChangesNoDraw(ExpressionTreeSearchSpace searchSpace)
    {
        Create(tryContinue: () => true).ShouldBe(Create(tryContinue: null));

        string[] Create(Func<bool>? tryContinue)
        {
            var random = RandomNumberGenerator.Create(1);
            return [.. Enumerable.Range(0, 200).Select(_ =>
            {
                var builder = searchSpace.GetRootPlacement().CreateBuilder();
                while (builder.Pending.Count > 0)
                    builder.TryExpand(builder.Pending[0], random, tryContinue: tryContinue).ShouldBeTrue();
                return builder.TryBuild(out var tree) ? tree.ToInfixString() : "";
            })];
        }
    }

    private static ExpressionTreeSearchSpace CreateProducts()
    {
        var (first, second) = (new Nonterminal("first"), new Nonterminal("second"));
        return new ExpressionTreeSearchSpace(grammar: new ExpressionGrammar(Model,
        [
            Model.Produces(Variable("x") * first, 1e9), Model.Produces(Variable("y") * second),
            .. first.ProducesAny(Sin(Variable("y")), Cos(Variable("y"))), .. second.ProducesAny(Sin(Variable("z")), Cos(Variable("z")))
        ]));
    }

    private static (ExpressionTreeBuilder Builder, string State) CreateStarted(ExpressionTreeSearchSpace searchSpace)
    {
        var builder = searchSpace.GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, searchSpace.Grammar is null ? Symbols.Addition : Symbols.Multiplication).ShouldBeTrue();
        return (builder, Describe(builder));
    }

    private static string GetNames(ExpressionTreeBuilder builder, ExpressionTreeBuilder.Position position)
    {
        var variables = builder.GetAllowedSymbols(position, arity: 0).OfType<VariableSymbol>();
        return string.Join(",", variables.SelectMany(symbol => builder.GetAllowedVariableNames(position, symbol)));
    }

    /// <summary>Writes down everything that a caller can ask the builder.</summary>
    private static string Describe(ExpressionTreeBuilder builder)
    {
        var positions = builder.Root.TraversePreOrder().Select(position =>
        {
            var allowed = position.IsPending ? string.Join(",", builder.GetAllowedSymbols(position).Select(symbol => symbol.Name)) + GetNames(builder, position) : position.Symbol!.Name;
            return $"{position.Depth}.{position.ChildIndex} {position.MinimumLength}-{position.MaximumLength} {allowed}";
        });
        return string.Join("; ", positions.Append($"{builder.Pending.Count} pending"));
    }
}
