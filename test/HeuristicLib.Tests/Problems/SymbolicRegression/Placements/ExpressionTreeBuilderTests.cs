using HEAL.HeuristicLib.Tests.TestSupport.Random;
using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

public sealed class ExpressionTreeBuilderTests
{
    private static readonly VariableSymbol Columns = Symbols.Variable(["x", "b", "v", "w"]);
    private static readonly DataSchema Inputs = new([new("x"), new("b", DType.Boolean), new("v", DType.Float64, [2]), new("w", DType.Float64, [3])]);

    private static readonly ExpressionTreeSearchSpace Space = new(
        9, 4, [Symbols.Mean, Symbols.Addition, Symbols.If, Symbols.Greater, Symbols.Segment, Symbols.Element, Columns, Symbols.Parameter()], Inputs);

    public static TheoryData<string, int, int, string?> SmallSpaces { get; } = new()
    {
        { "mean, +", 5, 3, "Float64" },
        { "mean, +, element", 4, 4, "Float64" },
        { "+, segment", 5, 3, "Float64[2]" },
        { "greater, if, mean", 6, 3, "Float64" },
        { "greater, not, any", 5, 3, "Boolean" },
        { "dot, segment", 4, 3, null },
        { "where, greater", 7, 3, null }
    };

    // The complete list of formulas is the independent answer to what can still follow.
    [Theory]
    [MemberData(nameof(SmallSpaces))]
    public void AllowedSymbols_AreExactlyThoseOfTheFormulasThatCanStillResult(string functions, int maximumLength, int maximumDepth, string? result)
    {
        Symbol[] symbols =
        [
            .. functions.Split(", ").Select(name => name switch
            {
                "+" => Symbols.Addition,
                "element" => (Symbol)Symbols.Element,
                "segment" => Symbols.Segment,
                _ => Symbols.FindBuiltIn(name)!
            }),
            Columns
        ];
        var searchSpace = new ExpressionTreeSearchSpace(maximumLength, maximumDepth, symbols, Inputs);
        if (result is not null)
            searchSpace = searchSpace.ForResult(result switch { "Boolean" => new(DType.Boolean), "Float64[2]" => new(DType.Float64, [2]), _ => new() });
        var formulas = Enumerate(searchSpace, maximumLength, maximumDepth).Where(root => searchSpace.Contains(new ExpressionTree(root))).ToArray();
        formulas.Length.ShouldBeGreaterThan(10);
        var random = RandomNumberGenerator.Create(5);
        LeafDepth?[] depths = [null, LeafDepth.AtMost(maximumDepth - 1), .. Enumerable.Range(1, maximumDepth).Select(depth => (LeafDepth?)LeafDepth.Exactly(depth))];

        searchSpace.GetRootPlacement().GetCandidateFullDepths().ShouldBe(
            Enumerable.Range(1, maximumDepth).Where(depth => formulas.Any(formula => HasLeaves(formula, LeafDepth.Exactly(depth)))));
        foreach (var leafDepth in depths)
        {
            var possible = formulas.Where(formula => HasLeaves(formula, leafDepth)).ToArray();
            for (var run = 0; run < 25; run++)
            {
                var builder = searchSpace.GetRootPlacement().CreateBuilder(leafDepth);
                var remaining = possible;
                Compare(builder, remaining);
                while (remaining.Length > 0 && builder.Pending.Count > 0)
                {
                    var position = builder.Pending[random.NextInt(builder.Pending.Count)];
                    builder.TryExpand(position, random).ShouldBeTrue();
                    ChooseDrawnValue(builder, position);
                    remaining = [.. remaining.Where(formula => Matches(builder.Root, formula))];
                    remaining.ShouldNotBeEmpty();
                    Compare(builder, remaining);
                }

                if (remaining.Length > 0)
                    builder.TryBuild(out _).ShouldBeTrue();
            }
        }
    }

    // A drawn position belongs to one type of array. Chosen, it allows all of them.
    private static void ChooseDrawnValue(ExpressionTreeBuilder builder, ExpressionTreeBuilder.Position position)
    {
        if (position.TryGetValue<Index>(out var index))
        {
            builder.TryUndo().ShouldBeTrue();
            builder.TryExpand(position, Symbols.Element, index).ShouldBeTrue();
        }
        else if (position.TryGetValue<Range>(out var range))
        {
            builder.TryUndo().ShouldBeTrue();
            builder.TryExpand(position, Symbols.Segment, range).ShouldBeTrue();
        }
    }

    private static void Compare(ExpressionTreeBuilder builder, ExpressionNode[] formulas)
    {
        builder.ProjectedMinimumLength.ShouldBe(formulas.Select(formula => formula.Length).DefaultIfEmpty(int.MaxValue).Min());
        foreach (var position in builder.Pending)
        {
            var parts = formulas.Select(formula => Find(position, formula)).ToArray();
            builder.GetAllowedSymbols(position).ShouldBe(parts.Select(part => part.Symbol).Distinct(), ignoreOrder: true);
            builder.GetAllowedVariableNames(position, Columns)
                .ShouldBe(parts.OfType<ExpressionNode<string>>().Select(part => part.Value).Distinct(), ignoreOrder: true);
            position.MinimumLength.ShouldBe(parts.Select(part => part.Length).DefaultIfEmpty(int.MaxValue).Min());
            position.MaximumLength.ShouldBeGreaterThanOrEqualTo(parts.Select(part => part.Length).DefaultIfEmpty(0).Max());
        }
    }

    // The order of the parts does not matter, only that all combinations of symbols and values occur.
    private static IEnumerable<ExpressionNode> Enumerate(ExpressionTreeSearchSpace searchSpace, int maximumLength, int maximumDepth)
    {
        if (maximumLength < 1 || maximumDepth < 1)
            return [];

        return searchSpace.Symbols.SelectMany(symbol => symbol switch
        {
            VariableSymbol variable => variable.Variables.Select(ExpressionNode (name) => variable.CreateNode(name)),
            Symbol<Index> element => EnumerateChildren(1).SelectMany(_ => Enumerable.Range(0, 3), ExpressionNode (children, position) => element.CreateNode(position, children)),
            Symbol<Range> segment => EnumerateChildren(1).SelectMany(
                _ => Enumerable.Range(0, 3).SelectMany(start => Enumerable.Range(start + 1, 3 - start).Select(end => start..end)),
                ExpressionNode (children, range) => segment.CreateNode(range, children)),
            _ => EnumerateChildren(symbol.Arity).Select(children => symbol.CreateNode(RandomNumberGenerator.NoRandom, children))
        });

        IEnumerable<ImmutableArray<ExpressionNode>> EnumerateChildren(int count, int usedLength = 1)
        {
            if (count == 0)
                return [[]];

            return EnumerateChildren(count - 1, usedLength + 1).SelectMany(
                first => Enumerate(searchSpace, maximumLength - usedLength - first.Sum(child => child.Length), maximumDepth - 1),
                ImmutableArray<ExpressionNode> (first, last) => [.. first, last]);
        }
    }

    private static bool HasLeaves(ExpressionNode node, LeafDepth? leafDepth, int depth = 1)
    {
        if (leafDepth is not LeafDepth wanted)
            return true;
        if (node.Arity == 0)
            return wanted.IsExact ? depth == wanted.Depth : depth <= wanted.Depth;

        return Enumerable.Range(0, node.Arity).All(child => HasLeaves(node.GetChild(child), wanted, depth + 1));
    }

    private static ExpressionNode Find(ExpressionTreeBuilder.Position position, ExpressionNode formula)
    {
        return position.Parent is null ? formula : Find(position.Parent, formula).GetChild(position.ChildIndex!.Value);
    }

    private static bool Matches(ExpressionTreeBuilder.Position position, ExpressionNode node)
    {
        if (position.IsPending)
            return true;
        if (!node.Symbol.Equals(position.Symbol)
            || (position.TryGetValue<string>(out var name) && ((ExpressionNode<string>)node).Value != name)
            || (position.TryGetValue<Index>(out var index) && !((ExpressionNode<Index>)node).Value.Equals(index))
            || (position.TryGetValue<Range>(out var range) && !((ExpressionNode<Range>)node).Value.Equals(range)))
            return false;

        return position.TraverseChildren().All(child => Matches(child, node.GetChild(child.ChildIndex!.Value)));
    }

    [Fact]
    public void AnExpansion_RestrictsItsSiblingsAndUndoRestoresThem()
    {
        var builder = Space.ForResult(new ExpressionType(DType.Float64, [2])).GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, Symbols.Addition).ShouldBeTrue();
        var (left, right) = (builder.Root.Child(0), builder.Root.Child(1));
        var before = Describe(builder);

        // A row of three elements cannot be added to one of two.
        builder.TryExpand(left, Columns, "x").ShouldBeTrue();
        builder.GetAllowedVariableNames(right, Columns).ShouldBe(["v"]);
        builder.TryExpand(right, Columns, "w").ShouldBeFalse();
        builder.TryUndo().ShouldBeTrue();
        Describe(builder).ShouldBe(before);

        builder.TryExpand(right, Columns, "v").ShouldBeTrue();
        builder.GetAllowedVariableNames(left, Columns).ShouldBe(["x", "v"]);
        builder.TryExpand(left, Columns, "x").ShouldBeTrue();
        builder.TryBuild(out var tree).ShouldBeTrue();
        tree.ToInfixString().ShouldBe("(x + v)");
    }

    [Fact]
    public void AnyOrderOfExpansionsAndUndos_RestoresEveryStep()
    {
        var random = RandomNumberGenerator.Create(9);
        for (var run = 0; run < 100; run++)
        {
            var builder = Space.GetRootPlacement().CreateBuilder(targetLength: random.NextInt(1, 10));
            var states = new Stack<string>();
            for (var step = 0; step < 40; step++)
            {
                if (builder.Pending.Count > 0 && random.NextInt(3) > 0)
                {
                    var before = Describe(builder);
                    if (builder.TryExpand(builder.Pending[random.NextInt(builder.Pending.Count)], random))
                        states.Push(before);
                    else
                        Describe(builder).ShouldBe(before);
                }
                else
                {
                    builder.TryUndo().ShouldBe(states.Count > 0);
                    if (states.TryPop(out var before))
                        Describe(builder).ShouldBe(before);
                }
            }
        }
    }

    // Everything that a caller can see.
    private static string Describe(ExpressionTreeBuilder builder, VariableSymbol? columns = null)
    {
        columns ??= Columns;
        var positions = builder.Root.TraversePreOrder().Select(position =>
            $"{position.Depth}/{position.ChildIndex}: {position.Symbol?.Name} {position.MinimumLength}..{position.MaximumLength} "
            + (position.IsPending ? string.Join(",", builder.GetAllowedSymbols(position).Select(symbol => symbol.Name)) + string.Join(",", builder.GetAllowedVariableNames(position, columns)) : ""));
        var pending = builder.Pending.Select(position => $"{position.Depth}/{position.ChildIndex}/{position.Parent?.Symbol?.Name}");
        return $"{builder.ProjectedMinimumLength}\n{string.Join("\n", positions)}\n{string.Join(" ", pending)}";
    }

    // A chosen symbol never draws, so what needs a draw does not fit without a value.
    [Fact]
    public void AChosenSymbol_NeedsFixedData()
    {
        var fixedStart = Symbols.Parameter(2.0);
        var space = new ExpressionTreeSearchSpace(7, 4, [Symbols.Addition, Symbols.Sigmoid, Columns, Symbols.Parameter("k", new UniformDoubleDistribution(0.0, 1.0)), fixedStart], Inputs);
        var builder = space.GetRootPlacement().CreateBuilder();

        builder.TryExpand(builder.Root, Columns).ShouldBeFalse();
        builder.TryExpand(builder.Root, space.Symbols[3]).ShouldBeFalse();
        builder.TryExpand(builder.Root, Symbols.Subtraction).ShouldBeFalse();
        builder.TryExpand(builder.Root, Symbols.Addition).ShouldBeTrue();
        builder.TryExpand(builder.Pending[0], fixedStart).ShouldBeTrue();
        builder.TryExpand(builder.Pending[0], Columns, "x").ShouldBeTrue();
        builder.TryBuild(out var tree).ShouldBeTrue();
        tree.ToInfixString().ShouldBe("(2 + x)");
        Should.Throw<ArgumentException>(() => space.GetRootPlacement().CreateBuilder() is var other && other.TryExpand(other.Root, Columns, "unknown"));
    }

    [Fact]
    public void PreferencesAndLimits_OnlyChooseAmongWhatFits()
    {
        var random = RandomNumberGenerator.Create(3);
        for (var run = 0; run < 50; run++)
        {
            var builder = Space.GetRootPlacement().CreateBuilder(targetLength: 3);
            builder.TryExpand(builder.Root, random, ExpansionPreference.Operation).ShouldBeTrue();
            builder.Root.Symbol!.Arity.ShouldBeGreaterThan(0);
            builder.ProjectedMinimumLength.ShouldBeLessThanOrEqualTo(3);

            var root = Space.GetRootPlacement().CreateBuilder();
            root.TryExpand(root.Root, random, ExpansionPreference.Operation, maximumSubtreeLength: 1).ShouldBeTrue();
            root.Root.Symbol!.Arity.ShouldBe(0);

            var shortest = Space.GetRootPlacement().CreateBuilder();
            shortest.TryExpand(shortest.Root, random, ExpansionPreference.Shortest).ShouldBeTrue();
            shortest.Root.Symbol!.Arity.ShouldBe(0);
        }
    }

    [Fact]
    public void AChoiceOfNothing_FailsWithoutARandomNumber()
    {
        var random = new SequenceRandomNumberGenerator();
        var builder = Space.GetRootPlacement().CreateBuilder();

        builder.TryExpand(builder.Root, random, allowedSymbols: []).ShouldBeFalse();
        builder.TryExpand(builder.Root, random, allowedSymbols: [Symbols.Sine]).ShouldBeFalse();
        builder.TryExpand(builder.Root, Columns, random, allowedNames: []).ShouldBeFalse();
        builder.TryExpand(builder.Root, Columns, RandomNumberGenerator.Create(1), allowedNames: ["w"]).ShouldBeTrue();
        builder.TryBuild(out var tree).ShouldBeTrue();
        tree.ToInfixString().ShouldBe("w");
    }

    [Fact]
    public void AnAttachedFormula_IsOneStep()
    {
        var builder = Space.ForResult(new ExpressionType()).GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, Symbols.Addition).ShouldBeTrue();
        var place = builder.Root.Child(0);

        builder.TryAttach(place, Variable("w", Columns).Build()).ShouldBeFalse();
        builder.TryAttach(place, (Mean(Variable("w", Columns)) + Variable("x", Columns)).Build()).ShouldBeTrue();
        place.TraversePreOrder().Select(position => position.Symbol).ShouldBe([Symbols.Addition, Symbols.Mean, Columns, Columns]);
        place.MinimumLength.ShouldBe(4);
        builder.Pending.ShouldBe([builder.Root.Child(1)]);
        builder.TryUndo().ShouldBeTrue();
        builder.Pending.ShouldBe([place, builder.Root.Child(1)]);
        place.TraverseChildren().ShouldBeEmpty();
    }

    [Fact]
    public void AWrongPosition_IsAnError()
    {
        var builder = Space.GetRootPlacement().CreateBuilder();
        var other = Space.GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, Symbols.Mean).ShouldBeTrue();
        var removed = builder.Root.Child(0);

        Should.Throw<ArgumentException>(() => builder.TryExpand(other.Root, Symbols.Mean)).Message.ShouldContain("another builder");
        Should.Throw<ArgumentException>(() => builder.GetAllowedSymbols(builder.Root)).Message.ShouldContain("already has a symbol");
        builder.TryUndo();
        Should.Throw<ArgumentException>(() => builder.TryExpand(removed, Symbols.Mean)).Message.ShouldContain("no longer exists");
        Should.Throw<InvalidOperationException>(() => removed.MinimumLength);
        Should.Throw<ArgumentOutOfRangeException>(() => builder.Root.Child(0));
        Should.Throw<ArgumentOutOfRangeException>(() => builder.TryExpand(builder.Root, RandomNumberGenerator.Create(1), maximumSubtreeLength: 0));
        Should.Throw<ArgumentOutOfRangeException>(() => Space.GetRootPlacement().CreateBuilder(targetLength: 0));
        Should.Throw<ArgumentOutOfRangeException>(() => LeafDepth.AtMost(0));
        Should.Throw<ArgumentException>(() => Space.GetRootPlacement().CreateBuilder(default(LeafDepth)));
    }

    // Long arrays have segments of lengths that the search space does not list in advance.
    [Fact]
    public void AnUndoOrAFailedCall_LeavesNoTrace()
    {
        var random = RandomNumberGenerator.Create(17);
        var columns = Symbols.Variable(["x", "n", "a", "c"]);
        var inputs = new DataSchema([new("x"), new("n", DType.Int32), new("a", DType.Float64, [150]), new("c", DType.Float64, [400])]);
        Symbol[] symbols = [Symbols.Mean, Symbols.Addition, Symbols.Segment, Symbols.Element, Symbols.Dot, Symbols.Greater, Symbols.Where, columns];
        var searchSpace = new ExpressionTreeSearchSpace(12, 5, symbols, inputs);
        var parts = Enumerable.Range(0, 60).Select(_ => GrowTreeCreator.Create(random, searchSpace)).ToArray();
        var failureCount = 0;
        for (var run = 0; run < 60; run++)
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder(random.NextInt(3) == 0 ? LeafDepth.Exactly(random.NextInt(1, 6)) : null);
            var states = new Stack<string>();
            for (var step = 0; step < 25; step++)
            {
                var before = Describe(builder, columns);
                var position = builder.Pending.Count == 0 ? null : builder.Pending[random.NextInt(builder.Pending.Count)];
                var isExpanded = position is not null && random.NextInt(6) switch
                {
                    0 => builder.TryExpand(position, random, maximumSubtreeLength: random.NextInt(1, 6)),
                    1 => builder.TryExpand(position, Symbols.Segment, random.NextInt(100)..random.NextInt(101, 420)),
                    2 => builder.TryExpand(position, columns, columns.Variables[random.NextInt(4)]),
                    3 => builder.TryExpand(position, searchSpace.Symbols[random.NextInt(symbols.Length)]),
                    4 => builder.TryAttach(position, parts[random.NextInt(parts.Length)]),
                    _ => builder.TryExpand(position, random, ExpansionPreference.Operation)
                };
                if (isExpanded)
                {
                    states.Push(before);
                    continue;
                }

                failureCount++;
                Describe(builder, columns).ShouldBe(before);
                if (states.TryPop(out var earlier))
                {
                    builder.TryUndo().ShouldBeTrue();
                    Describe(builder, columns).ShouldBe(earlier);
                }
            }
        }

        failureCount.ShouldBeGreaterThan(200);
    }

    // One function has 5,832 combinations, which are more than the search keeps, but every type must stay usable.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFunctionWithTooManyCombinations_KeepsItsTypes(bool isReversed)
    {
        int[] lengths = [.. Enumerable.Range(1, 18)];
        if (isReversed)
            Array.Reverse(lengths);
        var function = Symbols.Define("f", 4, x => Mean(x[0]) + Mean(x[1]) + Mean(x[2]) + x[3][17]);
        var columns = Symbols.Variable([.. lengths.Select(length => $"c{length}")]);
        var searchSpace = new ExpressionTreeSearchSpace(5, 2, [function, columns], new([.. lengths.Select(length => new ColumnSchema($"c{length}", DType.Float64, [length]))]))
            .ForResult(new ExpressionType());
        var random = RandomNumberGenerator.Create(4);
        var used = new HashSet<string>();
        for (var i = 0; i < 300; i++)
        {
            var formula = GrowTreeCreator.Create(random, searchSpace);
            searchSpace.ShouldFit(formula);
            used.UnionWith(formula.TraversePreOrder().OfType<ExpressionNode<string>>().Select(node => node.Value));

            var builder = searchSpace.GetRootPlacement().CreateBuilder();
            builder.TryExpand(builder.Root, function).ShouldBeTrue();
            foreach (var child in builder.Root.TraverseChildren().OrderBy(_ => random.NextDouble()).ToArray())
                builder.TryExpand(child, columns, child.ChildIndex == 3 ? "c18" : $"c{random.NextInt(1, 19)}").ShouldBeTrue();
        }

        used.Count.ShouldBe(18);
    }

    // Almost all combinations contain an array, but only those of numbers give a number.
    [Theory]
    [InlineData(5, 5)]
    [InlineData(20, 4)]
    public void AFunctionWithTooManyCombinations_StillGivesANumber(int columnCount, int arity)
    {
        var sum = Symbols.Define("f", arity, x => x.Aggregate((left, right) => left + right));
        ColumnSchema[] columns = [.. Enumerable.Range(2, columnCount).Select(length => new ColumnSchema($"c{length}", DType.Float64, [length]))];
        Symbol[] symbols =
        [
            .. Symbols.NumericOperations, .. Symbols.ComparisonOperations, .. Symbols.LogicalOperations, Symbols.ToFloat64, Symbols.ToInt32, Symbols.ToBoolean,
            Symbols.Where, Symbols.If, Symbols.Mean, Symbols.Dot, Symbols.Any, Symbols.Element, Symbols.Segment, sum,
            Symbols.Variable([.. columns.Select(column => column.Name)])
        ];
        var searchSpace = new ExpressionTreeSearchSpace(symbols: symbols, inputs: new(columns)).ForResult(new ExpressionType());
        var builder = searchSpace.GetRootPlacement().CreateBuilder();

        builder.TryExpand(builder.Root, sum).ShouldBeTrue();
        var random = RandomNumberGenerator.Create(1);
        Enumerable.Range(0, 500).Count(_ => GrowTreeCreator.Create(random, searchSpace).Root.Symbol.Equals(sum)).ShouldBeGreaterThan(0);
    }

    // Only one of up to 10,000 combinations gives an integer.
    [Theory]
    [InlineData(10, 3)]
    [InlineData(9, 8)]
    public void AFunctionWithTooManyCombinations_KeepsARareResult(int columnCount, int integerColumn)
    {
        var function = Symbols.Define("f", 4, x => x.Select(ExpressionDraft.Sum).Aggregate((left, right) => left + right));
        ColumnSchema[] columns = [.. Enumerable.Range(0, columnCount).Select(i => new ColumnSchema($"v{i}", i == integerColumn ? DType.Int32 : DType.Float64, [i + 1]))];
        var searchSpace = new ExpressionTreeSearchSpace(5, 2, [function, Symbols.Variable([.. columns.Select(column => column.Name)])], new(columns))
            .ForResult(new ExpressionType(DType.Int32));
        var builder = searchSpace.GetRootPlacement().CreateBuilder();

        builder.TryExpand(builder.Root, function).ShouldBeTrue();
        GrowTreeCreator.Create(RandomNumberGenerator.Create(1), searchSpace).ToInfixString().ShouldBe($"f({string.Join(", ", Enumerable.Repeat($"v{integerColumn}", 4))})");
    }

    // The second and the third input never fit together, which only shows after the first one is chosen.
    [Fact]
    public void ASearchForCombinations_EndsAlsoIfNothingFits()
    {
        var symbol = new NeverFittingSymbol();
        ColumnSchema[] columns = [.. Enumerable.Range(1, 50).Select(i => new ColumnSchema($"v{i}", DType.Float64, [2 * i]))];
        var searchSpace = new ExpressionTreeSearchSpace(5, 2, [symbol, Symbols.Variable([.. columns.Select(column => column.Name)])], new(columns));

        searchSpace.KnowsAllTypes.ShouldBeFalse();

        symbol.Count.ShouldBeInRange(100_000, 200_000);
    }

    // Only a condition and two values of the same length fit, and the columns of one kind come before those of the other.
    [Fact]
    public void ASelection_FitsToEveryLengthOfManyColumns()
    {
        int[] lengths = [.. Enumerable.Range(2, 100)];
        var columns = Symbols.Variable([.. lengths.Select(length => $"v{length}"), .. lengths.Select(length => $"b{length}")]);
        var inputs = new DataSchema(
            [.. lengths.Select(length => new ColumnSchema($"v{length}", DType.Float64, [length])), .. lengths.Select(length => new ColumnSchema($"b{length}", DType.Boolean, [length]))]);
        var searchSpace = new ExpressionTreeSearchSpace(5, 3, [Symbols.Mean, Symbols.Where, columns], inputs);

        foreach (var length in lengths)
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder();
            builder.TryExpand(builder.Root, Symbols.Where).ShouldBeTrue();
            builder.TryExpand(builder.Pending[^1], columns, $"v{length}").ShouldBeTrue();
            builder.GetAllowedVariableNames(builder.Pending[0], columns).ShouldBe([$"b{length}"]);
        }

        searchSpace.KnowsAllTypes.ShouldBeTrue();
    }

    [Fact]
    public void TheOrderOfTheChildren_DoesNotDecide()
    {
        var function = ArrayFunctions.TakeFour;
        var columns = Symbols.Variable([.. Enumerable.Range(1, 190).Select(length => $"c{length}")]);
        var searchSpace = new ExpressionTreeSearchSpace(
            5, 2, [function, columns], new([.. columns.Variables.Select((name, i) => new ColumnSchema(name, DType.Float64, [i + 1]))]));
        for (var child = 0; child < 4; child++)
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder();
            builder.TryExpand(builder.Root, function).ShouldBeTrue();
            builder.TryExpand(builder.Root.Child(child), columns, "c190").ShouldBeTrue($"child {child}");
            builder.GetAllowedVariableNames(builder.Pending[0], columns).ShouldBe(["c190"]);
        }
    }

    [Fact]
    public void ALengthOfAnArray_IsNotLostToTheOtherTypes()
    {
        var columns = Symbols.Variable(["x", "v"]);
        Symbol[] symbols =
        [
            .. Symbols.NumericOperations, .. Symbols.ComparisonOperations, .. Symbols.LogicalOperations, Symbols.ToFloat64, Symbols.ToInt32, Symbols.ToBoolean,
            Symbols.Where, Symbols.If, Symbols.Mean, Symbols.Dot, Symbols.Any, Symbols.Element, Symbols.Segment, columns
        ];
        var searchSpace = new ExpressionTreeSearchSpace(symbols: symbols, inputs: new([new("x"), new("v", DType.Float64, [64])])).ForResult(new ExpressionType());

        var types = searchSpace.Types.Table.Types;
        Enumerable.Range(1, 64).Where(length => !types.Contains(new ExpressionType(DType.Float64, [length]))).ShouldBeEmpty();
        for (var length = 1; length <= 64; length++)
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder();
            builder.TryExpand(builder.Root, Symbols.Dot).ShouldBeTrue();
            builder.TryExpand(builder.Root.Child(0), Symbols.Segment, 0..length).ShouldBeTrue($"length {length}");
        }
    }

    // Each position belongs to the array for which it was drawn. The weights of the columns decide about the array.
    [Theory]
    [InlineData(0.0, 1.0, 0.01)]
    [InlineData(1.0, 1.0, 0.505)]
    [InlineData(3.0, 1.0, 0.7525)]
    public void ADrawnElement_IsEvenlyDistributed(double shortWeight, double longWeight, double expectedShareOfFirst)
    {
        const int count = 4000;
        var columns = Symbols.Variable(["short", "long"], [shortWeight, longWeight]);
        var searchSpace = new ExpressionTreeSearchSpace(
            2, 2, [Symbols.Element, columns], new([new("short", DType.Float64, [1]), new("long", DType.Float64, [100])])).ForResult(new ExpressionType());
        var random = RandomNumberGenerator.Create(12);
        var creator = new FullTreeCreator { Depth = 2 };

        var elements = Enumerable.Range(0, count).Select(_ => creator.CreateCandidate(random, searchSpace).Root).OfType<ExpressionNode<Index>>().ToArray();

        if (shortWeight == 0.0)
            elements.ShouldNotContain(node => ((ExpressionNode<string>)node.GetChild(0)).Value == "short");

        // Five standard deviations of the number of elements at the first position.
        var tolerance = 5.0 * Math.Sqrt(expectedShareOfFirst * (1.0 - expectedShareOfFirst) * count);
        ((double)elements.Count(node => node.Value.Value == 0)).ShouldBe(expectedShareOfFirst * count, tolerance);
        ((double)elements.Count(node => ((ExpressionNode<string>)node.GetChild(0)).Value == "short")).ShouldBe(count * shortWeight / (shortWeight + longWeight), 5.0 * Math.Sqrt(count) / 2.0);
    }

    // With this weight, a random formula always has an element at its root. Its child still has to be a variable.
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void AVariableWithoutAWeight_IsNeverDrawn(int maximumDepth)
    {
        var columns = Symbols.Variable(["short", "long"], [0.0, 1.0]);
        var searchSpace = new ExpressionTreeSearchSpace(
            6, maximumDepth, [(Symbols.Element, double.PositiveInfinity), (columns, 1.0)], new([new("short", DType.Float64, [1]), new("long", DType.Float64, [100])]));
        var random = RandomNumberGenerator.Create(12);
        var creator = new FullTreeCreator { Depth = 2 };

        for (var i = 0; i < 500; i++)
        {
            creator.CreateCandidate(random, searchSpace).ToInfixString().ShouldStartWith("long[");
            GrowTreeCreator.Create(random, searchSpace).ToInfixString().ShouldStartWith("long[");
        }
    }

    // Only the function gives enough elements without a variable of weight 0. It needs one node more than a column.
    [Fact]
    public void ADrawnSegment_AlsoChoosesArraysThatNeedALongerPart()
    {
        var columns = Symbols.Variable(["x", "c1", "v", "w"], [1.0, 0.0, 0.0, 1.0]);
        var repeat = ArrayFunctions.RepeatTimes(10);
        var searchSpace = new ExpressionTreeSearchSpace(
            5, 4, [columns, repeat, Symbols.Addition, Symbols.Segment],
            new([new("x"), new("c1", DType.Float64, [1]), new("v", DType.Float64, [10]), new("w", DType.Float64, [2])])).ForResult(TypedSearchSpaces.Vector(5));
        var random = RandomNumberGenerator.Create(3);
        var tenCount = 0;
        for (var i = 0; i < 200; i++)
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder();
            builder.TryExpand(builder.Root, Symbols.Addition).ShouldBeTrue();
            builder.TryExpand(builder.Root.Child(0), random, allowedSymbols: [Symbols.Segment]).ShouldBeTrue();
            tenCount += builder.GetAllowedSymbols(builder.Root.Child(0).Child(0)).Contains(repeat) ? 1 : 0;
        }

        tenCount.ShouldBeGreaterThan(20);
    }

    // The draw fixed the length of 1,000, so a part of it is no longer possible, whether the search lists its length or not.
    [Theory]
    [InlineData(500)]
    [InlineData(501)]
    public void ADrawnOccurrence_KeepsItsInputAlsoForUnlistedTypes(int length)
    {
        var columns = Symbols.Variable(["v"]);
        var searchSpace = new ExpressionTreeSearchSpace(3, 3, [Symbols.Element, Symbols.Segment, columns], new([new("v", DType.Float64, [1000])])).ForResult(new ExpressionType());
        var builder = searchSpace.GetRootPlacement().CreateBuilder();
        var random = RandomNumberGenerator.Create(3);
        do
        {
            builder.TryUndo();
            builder.TryExpand(builder.Root, random, allowedSymbols: [Symbols.Element]).ShouldBeTrue();
        }
        while (!builder.GetAllowedVariableNames(builder.Root.Child(0), columns).Contains("v"));

        builder.Root.TryGetValue<Index>(out var index).ShouldBeTrue();
        index.Value.ShouldBeLessThan(length);
        var before = Describe(builder, columns);

        builder.TryExpand(builder.Root.Child(0), Symbols.Segment, 0..length).ShouldBeFalse();
        Describe(builder, columns).ShouldBe(before);
        builder.TryExpand(builder.Root.Child(0), columns, "v").ShouldBeTrue();
    }

    [Fact]
    public void ADrawnSegment_IsEvenlyDistributed()
    {
        const int count = 6000;
        var searchSpace = new ExpressionTreeSearchSpace(
            2, 2, [Symbols.Segment, Symbols.Variable(["one", "two"])], new([new("one", DType.Float64, [1]), new("two", DType.Float64, [2])]));
        var random = RandomNumberGenerator.Create(12);
        var creator = new FullTreeCreator { Depth = 2 };

        var counts = Enumerable.Range(0, count).Select(_ => creator.CreateCandidate(random, searchSpace).ToInfixString()).CountBy(text => text).ToDictionary();

        // Half of the segments belong to each column. One has a single segment and the other three.
        counts.Keys.ShouldBe(["one[..1]", "two[..1]", "two[1..2]", "two[..2]"], ignoreOrder: true);
        Math.Abs(counts["one[..1]"] - 3000).ShouldBeLessThan(200);
        counts.Where(entry => entry.Key.StartsWith("two", StringComparison.Ordinal)).ShouldAllBe(entry => Math.Abs(entry.Value - 1000) < 150);
    }

    [Fact]
    public void AFailedAttachment_DoesNotAddAType()
    {
        string[] names = [.. Enumerable.Range(0, 257).Select(i => $"c{i}")];
        var columns = Symbols.Variable(names);
        var inputs = new DataSchema([.. names.Select((name, i) => new ColumnSchema(name, DType.Float64, [i + 1]))]);
        var builder = new ExpressionTreeSearchSpace(4, 3, [Symbols.Addition, columns], inputs).GetRootPlacement().CreateBuilder();
        builder.TryExpand(builder.Root, Symbols.Addition).ShouldBeTrue();
        builder.TryExpand(builder.Root.Child(0), columns, names[1]).ShouldBeTrue();
        var before = Describe(builder, columns);

        // The type of the part is new, and nothing can add it to a column with another length.
        builder.TryAttach(builder.Root.Child(1), Variable(names[^1], columns).Build()).ShouldBeFalse();
        Describe(builder, columns).ShouldBe(before);

        builder.TryUndo().ShouldBeTrue();
        builder.TryExpand(builder.Root.Child(0), columns, names[^1]).ShouldBeTrue();
        builder.TryUndo().ShouldBeTrue();
        builder.TryExpand(builder.Root.Child(0), columns, names[1]).ShouldBeTrue();
        Describe(builder, columns).ShouldBe(before);
    }

    [Fact]
    public void AChosenValue_NeedNotBeOneThatTheSymbolDraws()
    {
        var element = new ChosenElementSymbol();
        var searchSpace = new ExpressionTreeSearchSpace(3, 3, [element, Columns], Inputs).ForResult(new ExpressionType());
        var builder = searchSpace.GetRootPlacement().CreateBuilder();

        builder.TryExpand(builder.Root, element, 5).ShouldBeFalse();
        builder.TryExpand(builder.Root, element, 2).ShouldBeTrue();
        builder.GetAllowedVariableNames(builder.Root.Child(0), Columns).ShouldBe(["w"]);
        builder.TryExpand(builder.Root.Child(0), Columns, "w").ShouldBeTrue();
        builder.TryBuild(out var tree).ShouldBeTrue();
        searchSpace.ShouldFit(tree);
    }

    // Four inputs with 64 lengths have millions of combinations, of which only 64 calculate.
    [Fact]
    public void AFunctionWithManyInputs_AcceptsEveryLength()
    {
        var function = ArrayFunctions.TakeFour;
        var columns = Symbols.Variable(["v"]);
        var searchSpace = new ExpressionTreeSearchSpace(9, 3, [function, Symbols.Segment, columns], new([new("v", DType.Float64, [64])])).ForResult(new ExpressionType());
        for (var length = 1; length <= 64; length++)
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder();
            builder.TryExpand(builder.Root, function).ShouldBeTrue();
            foreach (var child in builder.Root.TraverseChildren())
            {
                builder.TryExpand(child, Symbols.Segment, 0..length).ShouldBeTrue($"length {length}");
                builder.TryExpand(child.Child(0), columns, "v").ShouldBeTrue();
            }

            builder.TryBuild(out _).ShouldBeTrue();
            builder = searchSpace.GetRootPlacement().CreateBuilder();
            builder.TryExpand(builder.Root, function).ShouldBeTrue();
            builder.TryAttach(builder.Root.Child(2), new ExpressionTree(Symbols.Segment.CreateNode(0..length, columns.CreateNode("v")))).ShouldBeTrue($"length {length}");
        }
    }

    [Fact]
    public void ALimitForAPart_AlsoHoldsForUnlistedTypes()
    {
        var inputs = new DataSchema([new("v", DType.Float64, [1000]), new("x")]);
        var columns = Symbols.Variable(["v", "x"]);
        var searchSpace = new ExpressionTreeSearchSpace(9, 4, [Symbols.Addition, Symbols.Segment, columns], inputs);
        foreach (var length in Enumerable.Range(490, 20))
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder();

            builder.TryExpand(builder.Root, RandomNumberGenerator.Create(1), maximumSubtreeLength: 3, allowedSymbols: [Symbols.Addition]).ShouldBeTrue();
            builder.TryExpand(builder.Root.Child(0), Symbols.Segment, 0..length).ShouldBeFalse($"length {length}");
            builder.TryUndo().ShouldBeTrue();
            builder.TryExpand(builder.Root, RandomNumberGenerator.Create(1), maximumSubtreeLength: 4, allowedSymbols: [Symbols.Addition]).ShouldBeTrue();
            builder.TryExpand(builder.Root.Child(0), Symbols.Segment, 0..length).ShouldBeTrue($"length {length}");
        }
    }

    // The first columns use up the list of types, so the search never chooses the last ones by itself.
    [Fact]
    public void AFormulaWithUnlistedTypes_IsOnlyRefusedIfAPendingPositionNeedsOne()
    {
        string[] names = [.. Enumerable.Range(1, 300).Select(length => $"c{length}"), "x"];
        var columns = Symbols.Variable(names);
        var inputs = new DataSchema([.. names[..^1].Select((name, i) => new ColumnSchema(name, DType.Float64, [i + 1])), new ColumnSchema("x")]);
        var searchSpace = new ExpressionTreeSearchSpace(5, 4, [Symbols.Mean, Symbols.Addition, Symbols.Segment, ArrayFunctions.TakeFour, columns], inputs);
        var types = searchSpace.Types.Table.Types;
        var inference = new TypeInference(searchSpace.Types.VariableTypes);
        var random = RandomNumberGenerator.Create(8);
        var (builtCount, refusedCount) = (0, 0);
        foreach (var formula in Enumerate(maximumLength: 5).Select(node => new ExpressionTree(node)).Where(searchSpace.Contains))
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder();
            var open = new List<(ExpressionTreeBuilder.Position Position, ExpressionNode Node)> { (builder.Root, formula.Root) };
            var isRefused = false;
            while (open.Count > 0 && !isRefused)
            {
                var index = random.NextInt(open.Count);
                var (position, node) = open[index];
                open.RemoveAt(index);
                isRefused = node switch
                {
                    ExpressionNode<string> variable => !builder.TryExpand(position, columns, variable.Value),
                    ExpressionNode<Range> segment => !builder.TryExpand(position, Symbols.Segment, segment.Value),
                    _ => !builder.TryExpand(position, node.Symbol)
                };
                open.AddRange(isRefused
                    ? Enumerable.Range(0, node.Arity).Select(i => (position, node.GetChild(i)))
                    : position.TraverseChildren().Select((child, i) => (child, node.GetChild(i))));
            }

            if (isRefused)
            {
                refusedCount++;
                open.Any(entry => !types.Contains(GetType(entry.Node))).ShouldBeTrue(formula.ToInfixString());
                continue;
            }

            builtCount++;
            builder.TryBuild(out var built).ShouldBeTrue(formula.ToInfixString());
            built.ShouldBe(formula);
        }

        types.Contains(GetType(columns.CreateNode("c300"))).ShouldBeFalse();
        builtCount.ShouldBeGreaterThan(500);
        refusedCount.ShouldBeGreaterThan(50);

        ExpressionType GetType(ExpressionNode node)
        {
            inference.TryInfer(node, out var value).ShouldBeTrue();
            return value.Type!.Value;
        }

        IEnumerable<ExpressionNode> Enumerate(int maximumLength)
        {
            if (maximumLength < 1)
                return [];

            var shorter = Enumerate(maximumLength - 1).ToArray();
            string[] terminals = ["x", "c2", "c200", "c299", "c300"];
            return
            [
                .. terminals.Select(name => columns.CreateNode(name)),
                .. shorter.Select(child => Symbols.Mean.CreateNode(random, child)),
                .. new[] { 0..1, 0..200, 1..300 }.SelectMany(range => shorter.Select(child => Symbols.Segment.CreateNode(range, child))),
                .. shorter.SelectMany(left => shorter.Where(right => left.Length + right.Length < maximumLength).Select(right => Symbols.Addition.CreateNode(random, left, right))),
                .. maximumLength < 5 ? [] : terminals.Select(name => columns.CreateNode(name)).Select(node => ArrayFunctions.TakeFour.CreateNode(random, node, node, node, node))
            ];
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(1_000_000)]
    public void AnImpossibleLeafDepth_AllowsNothingAndCostsNothing(int depth)
    {
        var placement = Space.GetRootPlacement();
        placement.CreateBuilder();
        var before = GC.GetAllocatedBytesForCurrentThread();

        var builder = placement.CreateBuilder(LeafDepth.Exactly(depth));

        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBeLessThan(1_000_000);
        builder.GetAllowedSymbols(builder.Root).ShouldBeEmpty();
        builder.ProjectedMinimumLength.ShouldBe(int.MaxValue);
        builder.TryAttach(builder.Root, Variable("x", Columns).Build()).ShouldBeFalse();
    }

    [Fact]
    public void ARepeatedName_KeepsItsWeights()
    {
        var columns = Symbols.Variable(["x", "x", "y"], [0.0, 1.0, 0.0]);
        var searchSpace = new ExpressionTreeSearchSpace(1, 1, [columns]);
        var random = RandomNumberGenerator.Create(1);
        for (var i = 0; i < 20; i++)
        {
            var builder = searchSpace.GetRootPlacement().CreateBuilder();
            builder.GetAllowedVariableNames(builder.Root, columns).ShouldBe(["x", "y"]);
            builder.TryExpand(builder.Root, columns, random, ["x", "y"]).ShouldBeTrue();
            builder.Root.TryGetValue<string>(out var name).ShouldBeTrue();
            name.ShouldBe("x");
        }
    }

    [Fact]
    public void ARemovedPosition_ShowsNothing()
    {
        var builder = Space.GetRootPlacement().CreateBuilder();
        builder.TryAttach(builder.Root, (Variable("x", Columns) + Mean(Variable("v", Columns))).Build()).ShouldBeTrue();
        var removed = builder.Root.Child(1);
        builder.TryUndo().ShouldBeTrue();

        Action[] calls =
        [
            () => _ = removed.Symbol, () => _ = removed.IsPending, () => _ = removed.MinimumLength, () => _ = removed.MaximumLength, () => removed.Child(0),
            () => removed.TraverseChildren(), () => removed.TraversePreOrder(), () => removed.TryGetValue<string>(out _)
        ];
        calls.ShouldAllBe(call => Should.Throw<InvalidOperationException>(call, null as string).Message.Contains("no longer exists"));
    }

    // A segment of any length fits into the mean, and one of two lengths into the sum.
    [Fact]
    public void Segments_AreDrawnEvenlyWhereSeveralLengthsFit()
    {
        var columns = Symbols.Variable(["v"]);
        var searchSpace = new ExpressionTreeSearchSpace(4, 3, [Symbols.Addition, Symbols.Segment, columns], new([new("v", DType.Float64, [32])])).ForResult(new(DType.Float64, [32]));
        var parent = InfixExpressionParser.Parse("v + v[..1]");
        var placement = searchSpace.GetPlacement(parent.RootPoint.Child(1));
        var random = RandomNumberGenerator.Create(8);
        var wholeCount = 0;
        for (var i = 0; i < 1000; i++)
        {
            var builder = placement.CreateBuilder();
            builder.TryExpand(builder.Root, random, allowedSymbols: [Symbols.Segment]).ShouldBeTrue();
            builder.Root.TryGetValue<Range>(out var range);
            wholeCount += range.GetOffsetAndLength(32).Length == 32 ? 1 : 0;
        }

        // Of the 33 possible segments, one is the whole array.
        wholeCount.ShouldBeInRange(10, 80);
    }

    // The value of k belongs to the formula that stays. A new name gets the value of its first occurrence.
    [Fact]
    public void ANamedParameter_HasOneValue()
    {
        var k = Symbols.Parameter("k", 1.0);
        var m = Symbols.Parameter("m", new UniformDoubleDistribution(0.0, 1.0));
        var space = new ExpressionTreeSearchSpace(9, 4, [Symbols.Addition, k, m, Symbols.Variable(["x"])]);
        var parent = (Parameter(k, 5.0) + Variable("x")).Build(space);
        var placement = space.GetPlacement(parent.RootPoint.Child(1));
        var builder = placement.CreateBuilder();

        builder.TryExpand(builder.Root, Symbols.Addition).ShouldBeTrue();
        builder.TryExpand(builder.Pending[0], k).ShouldBeTrue();
        builder.TryExpand(builder.Pending[0], RandomNumberGenerator.Create(1), allowedSymbols: [m]).ShouldBeTrue();
        builder.TryBuild(out var part).ShouldBeTrue();
        placement.TryReplace(part, out var child).ShouldBeTrue();

        part.GetParameter<double>("k").Value.ShouldBe(5.0);
        child.ToInfixString(InfixConstantNotation.MarkParameters).ShouldStartWith("(param(k, 5) + (param(k, 5) + param(m, ");
    }
}
