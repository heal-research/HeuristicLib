using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>The formulas that a search can find: those within a length and a depth that use certain symbols and inputs.</summary>
/// <remarks>
/// <see cref="MaximumLength"/>, <see cref="MaximumDepth"/> and <see cref="SelectionWeights"/> are the only members a
/// <c>with</c> expression may set, and <see cref="ForResult"/> restricts the result. Setting the weights rebuilds every
/// derived sampler for the unchanged symbols; searching a different set of symbols means constructing a new search space.
/// </remarks>
public sealed record ExpressionTreeSearchSpace : SearchSpace<ExpressionTree>
{
    private const int MaximumPrecomputedArity = 2;

    private readonly Dictionary<int, ImmutableArray<Symbol>> symbolsByArity;
    private readonly Dictionary<int, WeightedItemSampler<Symbol>> samplerByArity;
    private readonly Dictionary<(int MinimumArity, int MaximumArity), WeightedItemSampler<Symbol>> samplerByArityRange;
    private readonly WeightedItemSampler<Symbol> sampler;
    private readonly WeightedItemSampler<Symbol> terminalSampler;
    private readonly WeightedItemSampler<Symbol>? unarySampler;
    private readonly WeightedItemSampler<Symbol>? binarySampler;
    private readonly WeightedItemSampler<Symbol>? unaryOrBinarySampler;
    private readonly int minimumPositiveArity;
    private readonly int maximumSymbolArity;
    private readonly HashSet<string> allowedVariableNames;
    private readonly bool allowsVariables;
    private readonly bool allowsParameters;
    private readonly ImmutableArray<ParameterSymbol> parameters;

    private readonly SearchSpaceTypes types;
    private readonly Lazy<bool> hasPlacementRestrictions;
    private readonly Lazy<TypeFrequencies> typeFrequencies;

    /// <summary>Creates a search space.</summary>
    /// <param name="maximumLength">The largest number of nodes.</param>
    /// <param name="maximumDepth">The largest depth. A single node has depth 1.</param>
    /// <param name="symbols">The symbols, or <see langword="null"/> for <see cref="Symbols.Defaults"/> of <paramref name="inputs"/>.</param>
    /// <param name="inputs">
    /// The columns that are available, with their element types and shapes. They add no symbols by themselves. Without them,
    /// every variable is one <see cref="double"/> per row.
    /// </param>
    /// <exception cref="ArgumentException">
    /// Both <paramref name="symbols"/> and <paramref name="inputs"/> are missing, a variable is no column, no symbol is a
    /// terminal, or two symbols declare a named parameter differently.
    /// </exception>
    public ExpressionTreeSearchSpace(
        int maximumLength = 25, int maximumDepth = 8, IReadOnlyList<Symbol>? symbols = null, DataSchema? inputs = null)
        : this(maximumLength, maximumDepth, symbols ?? GetDefaultSymbols(inputs), selectionWeights: null, inputs)
    {
    }

    /// <summary>Creates a search space whose symbols have different probabilities.</summary>
    /// <param name="maximumLength">The largest number of nodes.</param>
    /// <param name="maximumDepth">The largest depth. A single node has depth 1.</param>
    /// <param name="symbols">The symbols with their <see cref="SelectionWeights"/>.</param>
    /// <param name="inputs">
    /// <inheritdoc cref="ExpressionTreeSearchSpace(int, int, IReadOnlyList{Symbol}, DataSchema)" path="/param[@name='inputs']"/>
    /// </param>
    /// <inheritdoc cref="ExpressionTreeSearchSpace(int, int, IReadOnlyList{Symbol}, DataSchema)" path="/exception"/>
    public ExpressionTreeSearchSpace(
        int maximumLength, int maximumDepth, IReadOnlyList<(Symbol Symbol, double Weight)> symbols, DataSchema? inputs = null)
        : this(maximumLength, maximumDepth, [.. symbols.Select(entry => entry.Symbol)], [.. symbols.Select(entry => entry.Weight)], inputs)
    {
    }

    private ExpressionTreeSearchSpace(
        int maximumLength, int maximumDepth, IReadOnlyList<Symbol> symbols, IReadOnlyList<double>? selectionWeights, DataSchema? inputs)
    {
        if (maximumLength <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumLength));
        if (maximumDepth <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumDepth));

        MaximumLength = maximumLength;
        MaximumDepth = maximumDepth;
        var items = symbols.ToValueArray();
        if (items.IsEmpty)
            throw new ArgumentException("At least one symbol must be supplied.", nameof(symbols));

        sampler = new WeightedItemSampler<Symbol>(items, selectionWeights);

        symbolsByArity = Symbols
            .GroupBy(symbol => symbol.Arity)
            .ToDictionary(group => group.Key, group => group.ToImmutableArray());
        if (!symbolsByArity.TryGetValue(0, out var terminalSymbols))
            throw new ArgumentException("At least one terminal symbol must be allowed.", nameof(symbols));
        TerminalSymbols = terminalSymbols.ToValueArray();
        minimumPositiveArity = symbolsByArity.Keys.Where(arity => arity > 0).DefaultIfEmpty(int.MaxValue).Min();
        maximumSymbolArity = symbolsByArity.Keys.Max();

        // Both sampler dictionaries slice the configured weights, so the SelectionWeights accessor rebuilds them.
        samplerByArity = CreateAritySamplers();
        samplerByArityRange = CreateCommonRangeSamplers();
        terminalSampler = samplerByArity[0];
        samplerByArity.TryGetValue(1, out unarySampler);
        samplerByArity.TryGetValue(2, out binarySampler);
        samplerByArityRange.TryGetValue((1, 2), out unaryOrBinarySampler);
        allowedVariableNames = Symbols
            .OfType<VariableSymbol>()
            .SelectMany(symbol => symbol.Variables)
            .ToHashSet(StringComparer.Ordinal);
        allowsVariables = allowedVariableNames.Count > 0;
        parameters = [.. Symbols.OfType<ParameterSymbol>()];
        allowsParameters = !parameters.IsEmpty || Symbols.OfType<FunctionSymbol>().Any(function => !function.LocalParameters.IsEmpty);
        var conflict = parameters
            .Where(parameter => parameter.ParameterName is not null)
            .GroupBy(parameter => parameter.ParameterName, StringComparer.Ordinal)
            .Select(declarations => declarations.Distinct().ToArray())
            .FirstOrDefault(declarations => declarations.Length > 1);
        if (conflict is not null)
            throw new ArgumentException(conflict[0].DescribeDifference(conflict[1]), nameof(symbols));

        Inputs = inputs;
        types = new SearchSpaceTypes(Symbols, inputs, nameof(inputs));
        hasPlacementRestrictions = FindPlacementRestrictions();
        typeFrequencies = FindTypeFrequencies();
    }

    public int MaximumLength
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    }

    public int MaximumDepth
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    }

    public ValueArray<Symbol> Symbols => sampler.Items;
    public ValueArray<Symbol> TerminalSymbols { get; }

    /// <summary>Gets the available columns, or <see langword="null"/> if every variable is one <see cref="double"/> per row.</summary>
    public DataSchema? Inputs { get; }

    /// <summary>Gets the type that <see cref="ForResult"/> has set, or <see langword="null"/> if every type is allowed.</summary>
    public ExpressionType? RequiredResult
    {
        get;
        private init
        {
            field = value;
            if (value is ExpressionType type)
                types = types.ForResult(type);
            hasPlacementRestrictions = FindPlacementRestrictions();
            typeFrequencies = FindTypeFrequencies();
        }
    }

    /// <summary>
    /// Gets whether symbols can fail to fit together. It is <see langword="false"/> if every value is a single
    /// <see cref="DType.Float64"/> or <see cref="DType.Int32"/> number, every function calculates with every combination of
    /// them and <see cref="RequiredResult"/> allows each of them.
    /// </summary>
    /// <remarks>
    /// Then every formula within the length and the depth fits, and an operator need not ask <see cref="GetPlacement"/>.
    /// Only a formula that needs too many instructions remains possible, which <see cref="Contains"/> finds. It is always
    /// <see langword="true"/> with a symbol that draws data of its own, such as <see cref="SymbolicRegression.Symbols.Element"/>, because the
    /// types can depend on the data.
    /// </remarks>
    public bool HasPlacementRestrictions => hasPlacementRestrictions.Value;

    /// <inheritdoc cref="SearchSpaceTypes.VariableSchema"/>
    internal DataSchema VariableSchema => types.VariableSchema;

    internal SearchSpaceTypes Types => types;

    internal TypeFrequencies TypeFrequencies => typeFrequencies.Value;

    /// <summary>
    /// Gets the configured selection weights, exactly as supplied, or an empty collection for uniform selection.
    /// Setting them reweights <see cref="Symbols"/> and rebuilds the derived per-arity samplers; an empty collection
    /// restores uniform selection.
    /// </summary>
    public ValueArray<double> SelectionWeights
    {
        get => sampler.Weights;
        init
        {
            sampler = sampler with { Weights = value };
            typeFrequencies = FindTypeFrequencies();
            samplerByArity = CreateAritySamplers();
            samplerByArityRange = CreateCommonRangeSamplers();
            terminalSampler = samplerByArity[0];
            samplerByArity.TryGetValue(1, out unarySampler);
            samplerByArity.TryGetValue(2, out binarySampler);
            samplerByArityRange.TryGetValue((1, 2), out unaryOrBinarySampler);
        }
    }

    public bool AllowsVariables => allowsVariables;

    /// <summary>Gets whether expressions can hold adjustable numbers, also inside a defined function.</summary>
    public bool AllowsParameters => allowsParameters;

    /// <remarks>
    /// Equality covers the configured limits, symbols, selection weights, inputs and result only. The remaining members are
    /// lookup structures derived from those values in the constructor, and comparing them would degrade to reference equality.
    /// </remarks>
    public bool Equals(ExpressionTreeSearchSpace? other) =>
        other is not null
        && MaximumLength == other.MaximumLength
        && MaximumDepth == other.MaximumDepth
        && Symbols.Equals(other.Symbols)
        && SelectionWeights.Equals(other.SelectionWeights)
        && Equals(Inputs, other.Inputs)
        && RequiredResult == other.RequiredResult;

    public override int GetHashCode() =>
        HashCode.Combine(MaximumLength, MaximumDepth, Symbols, SelectionWeights, Inputs, RequiredResult);

    /// <summary>Returns the search space of those formulas whose value has the given type in each row.</summary>
    /// <param name="type">
    /// The type. <see cref="DType.Float64"/> also allows a formula that gives <see cref="DType.Int32"/>, because a calculation
    /// converts it by itself.
    /// </param>
    /// <remarks>If the search space already requires a type, both requirements hold.</remarks>
    /// <exception cref="ArgumentException">No value can meet both requirements.</exception>
    public ExpressionTreeSearchSpace ForResult(ExpressionType type)
    {
        if (type.DType is not (DType.Float64 or DType.Int32 or DType.Boolean))
            throw new ArgumentException($"No formula gives {type}.", nameof(type));
        if (RequiredResult is not ExpressionType required || IsAllowed(type, required))
            return this with { RequiredResult = type };
        if (IsAllowed(given: required, needed: type))
            return this;

        throw new ArgumentException($"The search space already requires formulas that give {required}, so none can give {type}.", nameof(type));
    }

    internal bool IsAllowedResult(ExpressionType type) => RequiredResult is not ExpressionType required || IsAllowed(type, required);

    private static bool IsAllowed(ExpressionType given, ExpressionType needed)
    {
        return given == needed || (given.DType == DType.Int32 && given with { DType = DType.Float64 } == needed);
    }

    /// <summary>Returns the place of a whole formula, for creating one.</summary>
    public ExpressionPlacement GetRootPlacement() => new(this, destination: null);

    /// <summary>Returns the place of one occurrence in a formula, for replacing it.</summary>
    public ExpressionPlacement GetPlacement(ExpressionPoint destination) => new(this, destination);

    public IReadOnlyList<Symbol> GetSymbols(int arity) =>
        symbolsByArity.TryGetValue(arity, out var symbols) ? symbols : [];

    internal bool HasNonTerminalWithMaxArity(int maximumArity) =>
        maximumArity >= 1 && minimumPositiveArity <= maximumArity;

    public Symbol SelectSymbol(int arity, IRandomNumberGenerator random)
    {
        if (arity == 0)
            return terminalSampler.Sample(random);
        if (arity == 1 && unarySampler is not null)
            return unarySampler.Sample(random);
        if (arity == 2 && binarySampler is not null)
            return binarySampler.Sample(random);

        if (!samplerByArity.TryGetValue(arity, out var aritySampler))
            throw new ArgumentException($"No symbols with arity {arity} are allowed.", nameof(arity));

        return aritySampler.Sample(random);
    }

    public Symbol SelectSymbol(int minimumArity, int maximumArity, IRandomNumberGenerator random)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minimumArity);
        ArgumentOutOfRangeException.ThrowIfLessThan(maximumArity, minimumArity);

        if (minimumArity == maximumArity)
            return SelectSymbol(minimumArity, random);

        var effectiveMaximumArity = Math.Min(maximumArity, maximumSymbolArity);
        if (minimumArity == effectiveMaximumArity)
            return SelectSymbol(minimumArity, random);

        if (minimumArity == 1 && effectiveMaximumArity == 2 && unaryOrBinarySampler is not null)
            return unaryOrBinarySampler.Sample(random);

        if (samplerByArityRange.TryGetValue((minimumArity, effectiveMaximumArity), out var rangeSampler))
            return rangeSampler.Sample(random);

        return CreateRangeSampler(minimumArity, maximumArity).Sample(random);
    }

    public Symbol? ResolveUniqueSymbol(Func<Symbol, bool> predicate)
    {
        Symbol? match = null;
        foreach (var symbol in Symbols)
        {
            if (!predicate(symbol))
                continue;
            if (match is not null)
                return null;
            match = symbol;
        }

        return match;
    }

    /// <summary>
    /// Returns whether the formula keeps the length and the depth, uses only the symbols and inputs, and calculates a value
    /// with an allowed type in at most 1,048,576 instructions.
    /// </summary>
    /// <remarks>
    /// <para>
    /// One row of a calculation with arrays must also fit into the memory of one array. The search space estimates both numbers
    /// without compiling the formula, so it rejects some formulas that would just fit.
    /// </para>
    /// <para>
    /// The sampling settings of a variable or an unnamed parameter do not matter. An unnamed parameter matches by its number
    /// type and bounds. A named parameter needs the same declaration, so that expressions of the search space can exchange it.
    /// </para>
    /// </remarks>
    public override bool Contains(ExpressionTree genotype)
    {
        if (genotype.Length > MaximumLength || genotype.Depth > MaximumDepth)
            return false;

        return ContainsNodes(genotype.Root) && CanCalculate(genotype.Root);
    }

    /// <summary>Returns whether a formula with allowed symbols and inputs gives an allowed result. It usually has nothing to check.</summary>
    internal bool CanCalculate(ExpressionNode root)
    {
        if (!HasPlacementRestrictions && !types.CanNeedTooMuch(MaximumLength, MaximumDepth))
            return true;

        if (!new TypeInference(types.VariableTypes).TryInfer(root, out var value) || !IsAllowedResult(value.Type!.Value))
            return false;

        // A regression converts an integer result.
        if (value.Type.Value.DType == DType.Int32)
            value = value.ConvertToFloat64();

        return !ExpressionCompiler.IsTooLong(root, value.InstructionCount) && value.BufferLength <= Array.MaxLength;
    }

    /// <summary>Returns whether all symbols and their data belong to the search space.</summary>
    internal bool ContainsNodes(ExpressionNode node)
    {
        if (!ContainsNode(node))
            return false;

        for (var i = 0; i < node.Arity; i++)
        {
            var child = node.GetChild(i);
            if (!ContainsNodes(child))
                return false;
        }

        return true;
    }

    internal bool ContainsNode(ExpressionNode node)
    {
        return node.Symbol switch
        {
            VariableSymbol variable => variable.Variables.All(allowedVariableNames.Contains),
            ParameterSymbol { ParameterName: null } parameter => parameters.Any(allowed =>
                allowed.ParameterName is null && allowed.IsInteger == parameter.IsInteger && allowed.HasSameBounds(parameter)),
            _ => Symbols.Contains(node.Symbol)
        };
    }

    private Lazy<bool> FindPlacementRestrictions() => new(() => types.NumberTypes.IsEmpty || !types.NumberTypes.All(IsAllowedResult));

    private Lazy<TypeFrequencies> FindTypeFrequencies() => new(() => new TypeFrequencies(this));

    /// <summary>Whether <see cref="Types"/> knows every type and combination, so that what it lacks is impossible.</summary>
    internal bool KnowsAllTypes => !HasPlacementRestrictions || types.Table.IsComplete;

    /// <summary>Explains why the search space has no formula within a depth, or returns <see langword="null"/> if it has one or could have one.</summary>
    internal string? FindMissingFormulaReason(int maximumDepth)
    {
        if (!HasPlacementRestrictions || !KnowsAllTypes)
            return null;

        var table = types.Table;
        var allowed = Enumerable.Range(0, table.Types.Count).Where(type => IsAllowedResult(table.Types[type])).ToArray();
        var type = RequiredResult is ExpressionType required ? required.ToString() : "a value";
        if (GetShortestLength(int.MaxValue) == TypeTable.Impossible)
            return $"no formula of its symbols returns {type}";
        if (GetShortestLength(maximumDepth) == TypeTable.Impossible)
            return $"a formula that returns {type} needs a depth of more than {maximumDepth}";

        var length = GetShortestLength(maximumDepth);
        return length > MaximumLength
            ? $"a formula that returns {type} needs at least {length} nodes within the maximum depth, but the maximum length is {MaximumLength}"
            : null;

        int GetShortestLength(int depth)
        {
            var lengths = table.GetLengths(depth, isExact: false).ByType;
            return allowed.Select(allowedType => lengths[allowedType]).DefaultIfEmpty(TypeTable.Impossible).Min();
        }
    }

    private WeightedItemSampler<Symbol> CreateRangeSampler(int minimumArity, int maximumArity)
    {
        var indexes = new List<int>();
        for (var i = 0; i < Symbols.Count; i++)
        {
            if (Symbols[i].Arity >= minimumArity && Symbols[i].Arity <= maximumArity)
                indexes.Add(i);
        }

        if (indexes.Count == 0)
            throw new ArgumentException($"No symbols with arity in [{minimumArity}, {maximumArity}] are allowed.", nameof(maximumArity));

        return CreateSampler(indexes);
    }

    private Dictionary<int, WeightedItemSampler<Symbol>> CreateAritySamplers() =>
        symbolsByArity.Keys.ToDictionary(
            arity => arity,
            arity => CreateSampler(Symbols
                .Select((symbol, index) => (Symbol: symbol, Index: index))
                .Where(entry => entry.Symbol.Arity == arity)
                .Select(entry => entry.Index)
                .ToArray()));

    private Dictionary<(int MinimumArity, int MaximumArity), WeightedItemSampler<Symbol>> CreateCommonRangeSamplers()
    {
        var samplers = new Dictionary<(int MinimumArity, int MaximumArity), WeightedItemSampler<Symbol>>();
        var precomputedMaximumArity = Math.Min(MaximumPrecomputedArity, maximumSymbolArity);
        for (var minimumArity = 0; minimumArity < precomputedMaximumArity; minimumArity++)
        {
            for (var maximumArity = minimumArity + 1; maximumArity <= precomputedMaximumArity; maximumArity++)
            {
                var indexes = Symbols
                    .Select((symbol, index) => (Symbol: symbol, Index: index))
                    .Where(entry => entry.Symbol.Arity >= minimumArity && entry.Symbol.Arity <= maximumArity)
                    .Select(entry => entry.Index)
                    .ToArray();
                if (indexes.Length > 0)
                    samplers.Add((minimumArity, maximumArity), CreateSampler(indexes));
            }
        }

        return samplers;
    }

    private WeightedItemSampler<Symbol> CreateSampler(IReadOnlyList<int> indexes) =>
        new(
            [.. indexes.Select(index => Symbols[index])],
            sampler.Weights.IsEmpty ? null : [.. indexes.Select(index => sampler.Weights[index])]);

    private static IReadOnlyList<Symbol> GetDefaultSymbols(DataSchema? inputs)
    {
        return inputs is null
            ? throw new ArgumentException("A search space needs symbols, or the inputs from which to choose them. Pass 'symbols', 'inputs' or both.", nameof(inputs))
            : SymbolicRegression.Symbols.Defaults(inputs);
    }
}
