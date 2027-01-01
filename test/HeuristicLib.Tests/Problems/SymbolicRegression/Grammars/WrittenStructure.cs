using System.Collections.Immutable;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>A rule of the library with a simple check of the finished formula that says the same.</summary>
internal sealed record WrittenRule(ExpressionRule Rule, Func<ExpressionNode, bool> IsSatisfiedBy);

/// <summary>Reads productions and rules as they are written, without anything that the library prepares from them.</summary>
internal static class WrittenStructure
{
    /// <summary>Follows every production. Names cannot go in circles, and each operation leads to smaller parts.</summary>
    /// <param name="grammar">The grammar.</param>
    /// <param name="root">The formula.</param>
    /// <param name="isDrawn">Whether a search must be able to draw the formula. It only draws the parameter that the pattern shows.</param>
    internal static bool Matches(ExpressionGrammar grammar, ExpressionNode root, bool isDrawn = false)
    {
        var known = new Dictionary<(string Name, ExpressionNode Node), bool>();
        return Matches(grammar.Start, root);

        bool Matches(ExpressionDraft pattern, ExpressionNode node)
        {
            return pattern switch
            {
                Nonterminal nonterminal => MatchesAny(nonterminal.Name, node),
                VariableDraft variable => node is ExpressionNode<string> { Symbol: VariableSymbol } occurrence && occurrence.Value == variable.Name,
                ConstantDraft constant => node.Symbol.Equals(constant.Symbol),
                ParameterDraft parameter => node.Symbol is ParameterSymbol declaration && MatchesParameter(parameter, declaration, isDrawn),
                FunctionDraft function => node.Symbol.Equals(function.Symbol) && MatchesInputs(function.Inputs, node),
                ValueDraft<Index> element => node is ExpressionNode<Index> occurrence && occurrence.Value.Equals(element.Value) && MatchesInputs(element.Inputs, node),
                ValueDraft<Range> segment => node is ExpressionNode<Range> occurrence && occurrence.Value.Equals(segment.Value) && MatchesInputs(segment.Inputs, node),
                _ => throw new ArgumentOutOfRangeException(nameof(pattern))
            };
        }

        bool MatchesInputs(IReadOnlyList<ExpressionDraft> inputs, ExpressionNode node) => inputs.Index().All(input => Matches(input.Item, node.GetChild(input.Index)));

        bool MatchesAny(string name, ExpressionNode node)
        {
            if (!known.TryGetValue((name, node), out var matches))
            {
                matches = grammar.Productions.Any(production => production.Head.Name == name && Matches(production.Pattern, node));
                known.Add((name, node), matches);
            }

            return matches;
        }
    }

    /// <summary>A pattern without a declaration only speaks about the name, the number type and the bounds, if it has some.</summary>
    private static bool MatchesParameter(ParameterDraft pattern, ParameterSymbol declaration, bool isDrawn)
    {
        if (pattern.IsExplicit && pattern.Symbol.ParameterName is not null)
            return declaration.Equals(pattern.Symbol);

        var needsBounds = isDrawn || pattern.IsExplicit || pattern.Symbol.LowerBound is not null || pattern.Symbol.UpperBound is not null;
        return declaration.ParameterName == pattern.Symbol.ParameterName
            && declaration.IsInteger == pattern.Symbol.IsInteger
            && (!needsBounds || HasSameBounds(declaration, pattern.Symbol));
    }

    internal static bool HasSameBounds(ParameterSymbol first, ParameterSymbol second) => Equals(first.LowerBound, second.LowerBound) && Equals(first.UpperBound, second.UpperBound);

    /// <summary>Lists every formula up to a length. A variable symbol stands for each of its variables.</summary>
    /// <param name="symbols">The symbols.</param>
    /// <param name="maximumLength">The largest length.</param>
    /// <param name="createOccurrences">Returns the occurrences of a symbol with children, each with other data. Without it, there is one.</param>
    internal static List<ExpressionNode> ListFormulas(
        IReadOnlyList<Symbol> symbols, int maximumLength, Func<Symbol, ImmutableArray<ExpressionNode>, IEnumerable<ExpressionNode>>? createOccurrences = null)
    {
        createOccurrences ??= (symbol, children) => [symbol.CreateNode(RandomNumberGenerator.Create(0), children)];
        var byLength = new List<ExpressionNode>[maximumLength + 1];
        byLength[1] =
        [
            .. symbols.Where(symbol => symbol.Arity == 0).SelectMany(symbol => symbol is VariableSymbol variable
                ? variable.Variables.Select(ExpressionNode (name) => variable.CreateNode(name))
                : [symbol.CreateNode(RandomNumberGenerator.Create(0))])
        ];
        for (var length = 2; length <= maximumLength; length++)
        {
            byLength[length] =
            [
                .. symbols.Where(symbol => symbol.Arity > 0).SelectMany(symbol =>
                    ListChildren(symbol.Arity, length - 1).SelectMany(children => createOccurrences(symbol, children)))
            ];
        }

        return [.. byLength.Skip(1).SelectMany(formulas => formulas)];

        IEnumerable<ImmutableArray<ExpressionNode>> ListChildren(int count, int length)
        {
            if (count == 0)
                return length == 0 ? [[]] : [];

            return Enumerable.Range(1, Math.Max(length - count + 1, 0))
                .SelectMany(first => byLength[first].SelectMany(child => ListChildren(count - 1, length - first).Select(rest => rest.Insert(0, child))));
        }
    }

    /// <summary>Counts the occurrences in a formula for which a condition holds.</summary>
    internal static int Count(ExpressionNode node, Predicate<ExpressionNode> isCounted)
    {
        return (isCounted(node) ? 1 : 0) + Enumerable.Range(0, node.Arity).Sum(i => Count(node.GetChild(i), isCounted));
    }

    /// <summary>Counts the occurrences on the way from the root to a leaf that has the most of them.</summary>
    internal static int CountNesting(ExpressionNode node, Predicate<ExpressionNode> isCounted)
    {
        return (isCounted(node) ? 1 : 0) + Enumerable.Range(0, node.Arity).Select(i => CountNesting(node.GetChild(i), isCounted)).DefaultIfEmpty(0).Max();
    }

    /// <summary>Returns whether a condition holds for no occurrence, including those at any distance below it.</summary>
    internal static bool HasNone(ExpressionNode node, Predicate<ExpressionNode> isFound) => Count(node, isFound) == 0;
}

/// <summary>A tiny world in which every formula can be listed.</summary>
internal sealed class SmallWorld
{
    private const int MaximumPatternLevel = 2;

    private static readonly ConstantSymbol Two = (ConstantSymbol)Constant(2.0).Build().Root.Symbol;
    private static readonly VariableSymbol Inputs1 = Symbols.Variable(["x", "v"]);
    private static readonly VariableSymbol Inputs2 = Symbols.Variable(["x"]);
    private static readonly ParameterSymbol<double> Free = Symbols.Parameter(0.5);
    private static readonly ParameterSymbol<double> Bounded = Symbols.Parameter(0.5, minimum: 0, maximum: 1);
    private static readonly ParameterSymbol<double> Named = Symbols.Parameter("p", 0.5);
    private static readonly FunctionSymbol Scaled = Symbols.Define("scaled", x => x * Parameter(0.5));

    private readonly Lazy<ImmutableArray<ExpressionTree>> formulas;

    private SmallWorld(Func<Symbol, ImmutableArray<ExpressionNode>, IEnumerable<ExpressionNode>>? createOccurrences = null)
    {
        formulas = new Lazy<ImmutableArray<ExpressionTree>>(() =>
            [.. WrittenStructure.ListFormulas(AllSymbols, MaximumLength, createOccurrences).Select(node => ExpressionTree.FromNode(node, RandomNumberGenerator.Create(0)))]);
    }

    /// <summary>Gets numbers, a truth value and functions for both. Only the constant and the variables have data.</summary>
    internal static SmallWorld Plain { get; } = new()
    {
        MaximumLength = 5,
        Inputs = new DataSchema([new("x"), new("y"), new("b", DType.Boolean)]),
        AllSymbols = [Symbols.Addition, Symbols.Less, Symbols.Logarithm, Symbols.If, Symbols.Variable(["x", "y", "b"]), Two],
        Results = [new ExpressionType(DType.Boolean), new ExpressionType(DType.Float64), new ExpressionType(DType.Float64)],
        Rules =
        [
            new(Symbols.Addition.AtMost(1), node => WrittenStructure.Count(node, IsAddition) <= 1),
            new(ExpressionRule.Variables("x", "y").AtLeast(2), node => WrittenStructure.Count(node, child => IsVariable(child, "x") || IsVariable(child, "y")) >= 2),
            new(ExpressionRule.AnyOf(Symbols.Addition, Symbols.Logarithm).Exactly(2), node => WrittenStructure.Count(node, child => IsAddition(child) || IsLogarithm(child)) == 2),
            new(ExpressionRule.RequireVariable("x"), node => WrittenStructure.Count(node, child => IsVariable(child, "x")) >= 1),
            new(ExpressionRule.AnyConstant.AtMost(0), node => WrittenStructure.Count(node, child => child.Symbol is ConstantSymbol) == 0),
            new(ExpressionRule.AnyTerminal.Exactly(2), node => WrittenStructure.Count(node, child => child.Arity == 0) == 2),
            new(Symbols.Logarithm.NoNesting(), node => WrittenStructure.CountNesting(node, IsLogarithm) <= 1),
            new(ExpressionRule.AnyOf(Symbols.Logarithm, Symbols.Addition).MaximumNesting(2), node => WrittenStructure.CountNesting(node, child => IsLogarithm(child) || IsAddition(child)) <= 2),
            new(Symbols.Logarithm.NotInside(Symbols.Addition), node => WrittenStructure.HasNone(node, parent => IsAddition(parent) && !WrittenStructure.HasNone(parent, IsLogarithm))),
            new(Symbols.Logarithm.OnlyOver("x", "y"), node => WrittenStructure.HasNone(node, parent => IsLogarithm(parent) && !IsVariable(parent.GetChild(0), "x") && !IsVariable(parent.GetChild(0), "y"))),
            new(Symbols.Addition.OnlyOver(ExpressionRule.AnyConstant, argument: 1), node => WrittenStructure.HasNone(node, parent => IsAddition(parent) && parent.GetChild(1).Symbol is not ConstantSymbol)),
            new(Symbols.Less.OnlyOver(ExpressionRule.AnyVariable, argument: 0), node => WrittenStructure.HasNone(node, parent => parent.Symbol.Equals(Symbols.Less) && parent.GetChild(0).Symbol is not VariableSymbol)),
            new(new BothRules(ExpressionRule.RequireVariable("y"), new NoDoubledPart()), node => WrittenStructure.Count(node, child => IsVariable(child, "y")) >= 1 && WrittenStructure.HasNone(node, parent => IsAddition(parent) && parent.GetChild(0).Equals(parent.GetChild(1))))
        ],
        Terminals = [_ => Variable("x"), _ => Variable("y"), _ => Variable("b"), _ => Constant(2.0), _ => Constant(2.0), _ => Constant(2.0)],
        Operations =
        [
            draw => draw() + draw(),
            draw => Apply(Symbols.Less, draw(), draw()),
            draw => Log(draw()),
            draw => Apply(Symbols.If, draw(), draw(), draw())
        ]
    };

    /// <summary>Gets a world whose nodes hold data: an array, its elements and segments, parameters, a defined function, and two groups with the variable x.</summary>
    internal static SmallWorld WithData { get; } = new(CreateWithData)
    {
        MaximumLength = 4,
        Inputs = new DataSchema([new("x"), new("v", DType.Float64, [2])]),
        AllSymbols = [Symbols.Addition, Symbols.Mean, Scaled, Symbols.Element, Symbols.Segment, Inputs1, Inputs2, Free, Bounded, Named],
        Results = [new ExpressionType(DType.Float64), new ExpressionType(DType.Float64), new ExpressionType(DType.Float64, [2])],
        Rules =
        [
            new(ExpressionRule.Variables("x").AtMost(1), node => WrittenStructure.Count(node, child => IsVariable(child, "x")) <= 1),
            // The name decides, whatever group it comes from.
            new(ExpressionRule.AnyOf(Inputs2).AtLeast(1), node => WrittenStructure.Count(node, child => IsVariable(child, "x")) >= 1),
            new(ExpressionRule.RequireVariable("v"), node => WrittenStructure.Count(node, child => IsVariable(child, "v")) >= 1),
            new(ExpressionRule.AnyOf(Free).AtMost(0), node => WrittenStructure.HasNone(node, IsFree)),
            new(ExpressionRule.AnyOf(Bounded).AtMost(1), node => WrittenStructure.Count(node, IsBounded) <= 1),
            new(ExpressionRule.AnyOf(Bounded, Named).Exactly(1), node => WrittenStructure.Count(node, child => IsBounded(child) || IsNamed(child)) == 1),
            new(ExpressionRule.AnyConstant.AtMost(0), _ => true),
            new(ExpressionRule.AnyTerminal.AtMost(1), node => WrittenStructure.Count(node, child => child.Arity == 0) <= 1),
            new(ExpressionRule.AnyOf(Symbols.Element).AtLeast(1), node => WrittenStructure.Count(node, IsElement) >= 1),
            new(ExpressionRule.AnyOf(Symbols.Segment).NoNesting(), node => WrittenStructure.CountNesting(node, IsSegment) <= 1),
            new(ExpressionRule.AnyOf(Scaled).NotInside(ExpressionRule.AnyOf(Symbols.Mean)), node => WrittenStructure.HasNone(node, parent => IsMean(parent) && !WrittenStructure.HasNone(parent, child => child.Symbol.Equals(Scaled)))),
            new(Scaled.OnlyOver(ExpressionRule.AnyVariable), node => WrittenStructure.HasNone(node, parent => parent.Symbol.Equals(Scaled) && parent.GetChild(0).Symbol is not VariableSymbol)),
            new(Symbols.Mean.OnlyOver(ExpressionRule.AnyOf(Symbols.Segment)), node => WrittenStructure.HasNone(node, parent => IsMean(parent) && !IsSegment(parent.GetChild(0))))
        ],
        Terminals =
        [
            hasOwnSymbols => hasOwnSymbols ? Variable("x") : Variable("x", Inputs2), _ => Variable("x", Inputs1), _ => Variable("v"), _ => Variable("v"),
            hasOwnSymbols => hasOwnSymbols ? Parameter(0.5) : Parameter(Free), _ => Parameter(Free), _ => Parameter(Bounded), _ => Parameter(0.5, 0, 1),
            _ => Parameter("p", 0.5), _ => Parameter(Named)
        ],
        Operations =
        [
            draw => draw() + draw(),
            draw => Mean(draw()),
            draw => Scaled.Call(draw()),
            draw => draw()[0],
            draw => draw()[1],
            draw => draw()[..1],
            draw => draw()[0..2]
        ]
    };

    internal required int MaximumLength { get; init; }

    internal required DataSchema Inputs { get; init; }

    internal required ValueArray<Symbol> AllSymbols { get; init; }

    /// <summary>Gets the types that a random search space can require.</summary>
    internal required ImmutableArray<ExpressionType> Results { get; init; }

    /// <summary>Gets rules of each kind. Their checks use nothing but the finished formula.</summary>
    internal required ImmutableArray<WrittenRule> Rules { get; init; }

    /// <summary>Gets every formula. Most of them cannot calculate.</summary>
    internal ImmutableArray<ExpressionTree> Formulas => formulas.Value;

    /// <summary>Gets the patterns without inputs. Some say less if the search space only has the symbols of its grammar.</summary>
    private ImmutableArray<Func<bool, ExpressionDraft>> Terminals { get; init; } = [];

    private ImmutableArray<Func<Func<ExpressionDraft>, ExpressionDraft>> Operations { get; init; } = [];

    /// <summary>Draws the pattern of a production.</summary>
    internal ExpressionDraft DrawPattern(IRandomNumberGenerator random, IReadOnlyList<Nonterminal> nonterminals, bool hasOwnSymbols)
    {
        return Draw(level: 0);

        ExpressionDraft Draw(int level)
        {
            return random.NextInt(level < MaximumPatternLevel ? 9 : 5) switch
            {
                < 3 => nonterminals[random.NextInt(nonterminals.Count)],
                < 5 => Terminals[random.NextInt(Terminals.Length)](hasOwnSymbols),
                _ => Operations[random.NextInt(Operations.Length)](() => Draw(level + 1))
            };
        }
    }

    /// <summary>Returns what the compiler says about the type, or <see langword="null"/> if the formula cannot calculate.</summary>
    internal ExpressionType? FindType(ExpressionTree tree)
    {
        try
        {
            return tree.Compile(Inputs).ResultType;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    // Everything that fits to an array with two elements.
    private static IEnumerable<ExpressionNode> CreateWithData(Symbol symbol, ImmutableArray<ExpressionNode> children)
    {
        if (symbol.Equals(Symbols.Element))
            return [Symbols.Element.CreateNode(0, children), Symbols.Element.CreateNode(1, children)];
        if (symbol.Equals(Symbols.Segment))
            return [Symbols.Segment.CreateNode(0..1, children), Symbols.Segment.CreateNode(1..2, children), Symbols.Segment.CreateNode(0..2, children)];

        return [symbol.CreateNode(RandomNumberGenerator.Create(0), children)];
    }

    private static bool IsAddition(ExpressionNode node) => node.Symbol.Equals(Symbols.Addition);

    private static bool IsLogarithm(ExpressionNode node) => node.Symbol.Equals(Symbols.Logarithm);

    private static bool IsMean(ExpressionNode node) => node.Symbol.Equals(Symbols.Mean);

    private static bool IsElement(ExpressionNode node) => node is ExpressionNode<Index>;

    private static bool IsSegment(ExpressionNode node) => node is ExpressionNode<Range>;

    private static bool IsFree(ExpressionNode node) => node.Symbol is ParameterSymbol { ParameterName: null, LowerBound: null };

    private static bool IsBounded(ExpressionNode node) => node.Symbol is ParameterSymbol { ParameterName: null, LowerBound: not null };

    // Unlike an unnamed parameter, a named one counts by its whole declaration.
    private static bool IsNamed(ExpressionNode node) => node.Symbol.Equals(Named);

    private static bool IsVariable(ExpressionNode node, string name) => node is ExpressionNode<string> { Symbol: VariableSymbol } variable && variable.Value == name;
}

/// <summary>Combines two rules, as a rule from outside the library can, and only looks at the finished formula.</summary>
internal sealed record BothRules(ExpressionRule First, ExpressionRule Second) : ExpressionRule
{
    public override string Description => $"{First.Description} and {Second.Description}";

    public override bool IsSatisfiedBy(ExpressionTree tree) => First.IsSatisfiedBy(tree) && Second.IsSatisfiedBy(tree);
}

/// <summary>Forbids a sum of two equal parts, and also recognizes them while they are being built.</summary>
internal sealed record NoDoubledPart : ExpressionRule
{
    public override string Description => "no sum of two equal terminals or parts";

    public override bool IsSatisfiedBy(ExpressionTree tree)
    {
        return !tree.RootPoint.TraversePreOrder().Any(IsDoubled);
    }

    protected override bool RejectsPartial(ExpressionPlacement placement, ExpressionTreeBuilder.Position root)
    {
        return root.TraversePreOrder().Any(position => Symbols.Addition.Equals(position.Symbol) && GetName(position.Child(0)) is string name && name == GetName(position.Child(1)));
    }

    protected override ValueArray<ExpressionPoint> FindViolations(ExpressionTree tree) => [.. tree.RootPoint.TraversePreOrder().Where(IsDoubled)];

    private static bool IsDoubled(ExpressionPoint point) => point.Node.Symbol.Equals(Symbols.Addition) && point.Node.GetChild(0).Equals(point.Node.GetChild(1));

    private static string? GetName(ExpressionTreeBuilder.Position position) => position.TryGetValue<string>(out var name) ? name : null;
}

/// <summary>A search space with a random grammar, random rules or both, and a check that only reads what is written.</summary>
internal sealed record RestrictedSpace(SmallWorld World, ExpressionTreeSearchSpace SearchSpace, ImmutableArray<WrittenRule> Rules)
{
    /// <summary>Returns whether a formula belongs to the search space, without asking the search space.</summary>
    internal bool IsValid(ExpressionTree tree)
    {
        return tree.Length <= SearchSpace.MaximumLength
            && tree.Depth <= SearchSpace.MaximumDepth
            && WrittenStructure.HasNone(tree.Root, node => !HasSymbol(node))
            && (SearchSpace.Grammar is null || WrittenStructure.Matches(SearchSpace.Grammar, tree.Root))
            && Rules.All(rule => rule.IsSatisfiedBy(tree.Root))
            && World.FindType(tree) is ExpressionType type
            && (SearchSpace.RequiredResult is not ExpressionType required || type == required);
    }

    /// <summary>Returns whether random choices can create a valid formula.</summary>
    internal bool CanBeDrawn(ExpressionTree valid) => SearchSpace.Grammar is null || WrittenStructure.Matches(SearchSpace.Grammar, valid.Root, isDrawn: true);

    /// <summary>Lists the formulas of the world. A grammar without symbols declares some in its own way, so those formulas follow as well.</summary>
    private ExpressionTree[] ListFormulas()
    {
        return SearchSpace.Symbols == World.AllSymbols
            ? [.. World.Formulas]
            : [.. World.Formulas.Concat(World.Formulas.Select(WithOwnDeclarations)).Distinct()];
    }

    /// <summary>Writes each variable and parameter with the first declaration of the search space that says the same about it.</summary>
    internal ExpressionTree WithOwnDeclarations(ExpressionTree tree)
    {
        return ExpressionTree.FromNode(Rewrite(tree.Root), _ => 0.5, tree);

        ExpressionNode Rewrite(ExpressionNode node)
        {
            if (node is ExpressionNode<string> { Symbol: VariableSymbol } variable)
                return SearchSpace.Symbols.OfType<VariableSymbol>().FirstOrDefault(group => group.Variables.Contains(variable.Value))?.CreateNode(variable.Value) ?? node;
            if (node.Symbol is ParameterSymbol parameter)
            {
                var declaration = SearchSpace.Symbols.OfType<ParameterSymbol>()
                    .FirstOrDefault(own => own.ParameterName == parameter.ParameterName && WrittenStructure.HasSameBounds(own, parameter)) ?? parameter;
                return declaration.ParameterName is null ? declaration.CreateOccurrence(0.5) : declaration.CreateNode(RandomNumberGenerator.Create(0));
            }

            return node.Arity == 0 ? node : node.WithChildren([.. Enumerable.Range(0, node.Arity).Select(i => Rewrite(node.GetChild(i)))]);
        }
    }

    // Groups of variables count by their names, and unnamed parameters by their bounds.
    private bool HasSymbol(ExpressionNode node)
    {
        if (node.Symbol is VariableSymbol group)
            return group.Variables.All(name => SearchSpace.Symbols.OfType<VariableSymbol>().Any(own => own.Variables.Contains(name)));

        return SearchSpace.Symbols.Any(symbol => (symbol, node.Symbol) switch
        {
            (ParameterSymbol { ParameterName: null } own, ParameterSymbol { ParameterName: null } other) =>
                own.IsInteger == other.IsInteger && WrittenStructure.HasSameBounds(own, other),
            _ => symbol.Equals(node.Symbol)
        });
    }

    /// <summary>Lists random search spaces with the formulas of the world and those of them that they should contain.</summary>
    internal static IEnumerable<(RestrictedSpace Space, ExpressionTree[] Formulas, HashSet<ExpressionTree> Valid)> DrawSmall(
        SmallWorld world, IRandomNumberGenerator random, int count)
    {
        foreach (var space in Draw(world, random, count, world.MaximumLength, maximumDepth: 4))
        {
            var formulas = space.ListFormulas();
            yield return (space, formulas, formulas.Where(space.IsValid).ToHashSet());
        }
    }

    /// <summary>Lists random spaces over the symbols of a world, also those without any formula.</summary>
    internal static IEnumerable<RestrictedSpace> Draw(SmallWorld world, IRandomNumberGenerator random, int count, int maximumLength, int maximumDepth)
    {
        for (var i = 0; i < count; i++)
        {
            // Without symbols, a search space takes those of its grammar, and then several of them may fit to one pattern.
            var hasOwnSymbols = random.NextInt(3) == 0;
            var grammar = random.NextInt(5) == 0 ? null : DrawGrammar(world, random, hasOwnSymbols);
            WrittenRule[] rules = [.. Enumerable.Range(0, random.NextInt(3)).Select(_ => world.Rules[random.NextInt(world.Rules.Length)])];
            var searchSpace = new ExpressionTreeSearchSpace(
                random.NextInt(4) == 0 ? random.NextInt(1, maximumLength) : maximumLength, random.NextInt(1, maximumDepth + 1),
                hasOwnSymbols && grammar is not null ? null : world.AllSymbols, world.Inputs, grammar, [.. rules.Select(rule => rule.Rule)]);
            if (random.NextInt(3) > 0)
                searchSpace = searchSpace.ForResult(world.Results[random.NextInt(world.Results.Length)]);

            yield return new RestrictedSpace(world, searchSpace, [.. rules]);
        }
    }

    private static ExpressionGrammar DrawGrammar(SmallWorld world, IRandomNumberGenerator random, bool hasOwnSymbols)
    {
        while (true)
        {
            var nonterminals = Enumerable.Range(0, random.NextInt(1, 5)).Select(i => new Nonterminal($"n{i}")).ToArray();
            var productions = nonterminals.SelectMany(head => Enumerable.Range(0, random.NextInt(1, 7))
                .Select(_ => head.Produces(world.DrawPattern(random, nonterminals, hasOwnSymbols), random.NextInt(1, 4)))).ToArray();
            try
            {
                return new ExpressionGrammar(nonterminals[0], productions);
            }
            catch (ArgumentException)
            {
                // Many random productions are mistakes, such as a pattern that occurs twice.
            }
        }
    }
}
