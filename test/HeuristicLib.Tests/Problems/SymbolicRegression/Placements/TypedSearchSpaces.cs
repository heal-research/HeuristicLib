namespace HEAL.HeuristicLib.Tests.SymbolicRegression;

/// <summary>Search spaces with integers, truth values and arrays, and symbols that only use the public API.</summary>
internal static class TypedSearchSpaces
{
    internal static readonly ExpressionType Number = new();
    internal static readonly ExpressionType Truth = new(DType.Boolean);

    private static readonly FunctionSymbol[] Functions =
    [
        .. Symbols.NumericOperations, .. Symbols.ComparisonOperations, .. Symbols.LogicalOperations,
        Symbols.ToFloat64, Symbols.ToInt32, Symbols.ToBoolean, Symbols.IsFinite, Symbols.Where, Symbols.If,
        Symbols.Sum, Symbols.Mean, Symbols.Min, Symbols.Max, Symbols.Std, Symbols.ArgMax, Symbols.Norm, Symbols.Dot, Symbols.Any, Symbols.All,
        Symbols.Define("spread", x => (x - ExpressionDraft.Mean(x)) * ExpressionDraft.Parameter(0.5)),
        Symbols.Define("pickLast", x => x[^1]),
        Symbols.Function("half", x => x / 2.0),
        Symbols.Function("isLarge", x => x > 1.0),
        ArrayFunctions.TakeLength(37), ArrayFunctions.Repeat, ArrayFunctions.TakeThree, ArrayFunctions.TakeFour
    ];

    private static readonly ColumnSchema[] Columns =
    [
        new("x"), new("y"), new("i", DType.Int32), new("b", DType.Boolean),
        new("v2", DType.Float64, [2]), new("v3", DType.Float64, [3]), new("v7", DType.Float64, [7]), new("one", DType.Float64, [1]),
        new("i3", DType.Int32, [3]), new("b3", DType.Boolean, [3]), new("m", DType.Float64, [4, 3])
    ];

    private static readonly ColumnSchema[] LargeColumns =
    [
        new("v100", DType.Float64, [100]), new("v640", DType.Float64, [640]), new("i1000", DType.Int32, [1000]), new("b100", DType.Boolean, [100]),
        new("m200", DType.Float64, [200, 3])
    ];

    // More shapes than the search looks at.
    private static readonly ColumnSchema[] ManyColumns = [.. Enumerable.Range(1, 300).Select(length => new ColumnSchema($"c{length}", DType.Float64, [length]))];

    internal static ExpressionType Vector(int length, DType dType = DType.Float64) => new(dType, [length]);

    /// <summary>Chooses columns, symbols, limits and the result at random. The search space can be without any formula.</summary>
    /// <param name="random">Draws all choices.</param>
    /// <param name="hasLargeArrays">Whether some of the columns are too large for the search to know all their types.</param>
    internal static ExpressionTreeSearchSpace Create(IRandomNumberGenerator random, bool hasLargeArrays = false)
    {
        ColumnSchema[] columns = [.. Choose(Columns, random.NextInt(1, 6)), .. hasLargeArrays ? Choose(LargeColumns, random.NextInt(1, 4)) : []];
        if (hasLargeArrays && random.NextInt(5) == 0)
            columns = [.. columns, .. ManyColumns];
        var symbols = new List<Symbol>(Choose(Functions, random.NextInt(1, 15))) { Symbols.Variable([.. columns.Select(column => column.Name)]) };
        symbols.AddRange(Choose<Symbol>(
            [
                Symbols.Element, Symbols.Segment, new OwnElementSymbol(), new OwnSegmentSymbol(), Symbols.Constant(2.0), Symbols.Constant(true),
                Symbols.Constant(3), Symbols.Parameter(), Symbols.Parameter(1, minimum: 0, maximum: 4), Symbols.Parameter("k", 0.5),
                new RareTruthSymbol(5), new DigitSymbol(), new WantedTruthSymbol(), new DrawnSumSymbol(2), new DrawnSumSymbol(3), new ColumnSymbol("hidden"), new ColumnElementSymbol("hiddenVector", 5)
            ],
            random.NextInt(0, 7)));

        DataSchema inputs = new([.. columns, new("hidden", DType.Int32), new("hiddenVector", DType.Float64, [5])]);
        var searchSpace = new ExpressionTreeSearchSpace(random.NextInt(1, 21), random.NextInt(1, 8), symbols, inputs);
        ExpressionType[] results = [Number, Truth, new(DType.Int32), Vector(2), Vector(3), .. columns.Select(column => new ExpressionType(column.DType, column.Shape))];
        return random.NextInt(6) switch
        {
            < 2 => searchSpace,
            < 4 => searchSpace.ForResult(Number),
            _ => searchSpace.ForResult(results[random.NextInt(results.Length)])
        };

        T[] Choose<T>(T[] items, int count) => [.. items.OrderBy(_ => random.NextDouble()).Take(count)];
    }

    /// <summary>Checks a formula with the compiler, which does not know about the search space.</summary>
    internal static void ShouldFit(this ExpressionTreeSearchSpace searchSpace, ExpressionTree expression)
    {
        var text = expression.ToInfixString();
        searchSpace.Contains(expression).ShouldBeTrue(text);
        var type = expression.Compile(searchSpace.Inputs!).ResultType;
        if (searchSpace.RequiredResult is ExpressionType required)
            (type == required || type with { DType = DType.Float64 } == required && type.DType == DType.Int32).ShouldBeTrue($"{text} gives {type} instead of {required}");
    }
}

/// <summary>Reads one element, as the built-in symbol does.</summary>
internal sealed record OwnElementSymbol() : Symbol<int>("ownElement", 1)
{
    public override bool SupportsLocalPerturbation => true;

    protected override int CreateValue(IRandomNumberGenerator random) => 0;

    protected override bool TryCreateValue(
        IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out int value)
    {
        value = 0;
        if (inputs[0].Shape.Rank == 0)
            return false;

        value = random.NextInt(inputs[0].Shape[0]);
        return true;
    }

    protected override bool TryPerturbValue(
        int value, IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out int perturbed)
    {
        return TryCreateValue(random, inputs, result, out perturbed);
    }

    protected override void Emit(ExpressionNode<int> node, IExpressionEmitter emitter)
    {
        emitter.EmitChild(0);
        emitter.EmitElement(node.Value);
    }
}

internal sealed record Window(int Start, int Length);

/// <summary>Reads neighboring elements, as the built-in symbol does, but stores them in another way.</summary>
internal sealed record OwnSegmentSymbol() : Symbol<Window>("ownSegment", 1)
{
    public override bool SupportsLocalPerturbation => true;

    protected override bool AllowsValue(Window value) => value is { Start: >= 0, Length: > 0 };

    protected override Window CreateValue(IRandomNumberGenerator random) => new(0, 1);

    protected override bool TryCreateValue(
        IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out Window value)
    {
        value = new Window(0, 1);
        if (inputs[0].Shape.Rank == 0)
            return false;

        var available = inputs[0].Shape[0];
        var length = random.NextInt(1, available + 1);
        if (result is ExpressionType needed)
            length = needed.Shape.Rank == 0 ? 0 : needed.Shape[0];
        if (length < 1 || length > available)
            return false;

        value = new Window(random.NextInt(available - length + 1), length);
        return true;
    }

    protected override bool TryPerturbValue(
        Window value, IRandomNumberGenerator random, ReadOnlySpan<ExpressionType> inputs, ExpressionType? result, out Window perturbed)
    {
        return TryCreateValue(random, inputs, result, out perturbed);
    }

    protected override void Emit(ExpressionNode<Window> node, IExpressionEmitter emitter)
    {
        emitter.EmitChild(0);
        emitter.EmitSegment(node.Value.Start..(node.Value.Start + node.Value.Length));
    }
}
