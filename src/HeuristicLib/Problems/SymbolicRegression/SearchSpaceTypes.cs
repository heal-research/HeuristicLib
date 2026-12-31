using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>What follows from the symbols and inputs of a search space. All copies with other limits or weights share it.</summary>
/// <remarks>Everything is calculated at its first use, because most search spaces of ordinary numbers need little of it.</remarks>
internal sealed class SearchSpaceTypes
{
    private readonly ValueArray<Symbol> symbols;
    private readonly Lazy<TypeTable> table;
    private readonly Lazy<ImmutableArray<ExpressionType>> numberTypes;
    private readonly Lazy<(double Size, double UseCount)?> growth;

    /// <exception cref="ArgumentException">A variable is no column of <paramref name="inputs"/>, or expressions cannot read it.</exception>
    internal SearchSpaceTypes(ValueArray<Symbol> symbols, DataSchema? inputs, string inputsParameterName)
    {
        this.symbols = symbols;
        var names = symbols.OfType<VariableSymbol>().SelectMany(symbol => symbol.Variables).Distinct(StringComparer.Ordinal).ToArray();
        if (inputs is not null)
        {
            var problems = names.Select(name => TypeRules.FindColumnProblem(inputs, name)).OfType<string>().ToArray();
            if (problems.Length > 0)
                throw new ArgumentException(string.Join(" ", problems), inputsParameterName);
        }

        VariableSchema = new DataSchema([.. names.Select(name => inputs?[name] ?? new ColumnSchema(name))]);
        VariableTypes = inputs?.Columns
            .Where(column => TypeRules.FindColumnProblem(inputs, column.Name) is null)
            .ToDictionary(column => column.Name, column => new ExpressionType(column.DType, column.Shape), StringComparer.Ordinal);
        table = new Lazy<TypeTable>(() => new TypeTable(symbols, VariableTypes, requiredType: null));
        numberTypes = new Lazy<ImmutableArray<ExpressionType>>(FindNumberTypes);
        growth = new Lazy<(double, double)?>(FindGrowth);
    }

    private SearchSpaceTypes(SearchSpaceTypes other, ExpressionType requiredType)
    {
        symbols = other.symbols;
        VariableSchema = other.VariableSchema;
        VariableTypes = other.VariableTypes;
        numberTypes = other.numberTypes;
        growth = other.growth;
        table = new Lazy<TypeTable>(() => new TypeTable(symbols, VariableTypes, requiredType));
    }

    /// <summary>Returns the same for a search space whose formulas must have a type. Only for an array, the table depends on it.</summary>
    internal SearchSpaceTypes ForResult(ExpressionType type) => type.Shape.Rank == 0 ? this : new SearchSpaceTypes(this, type);

    /// <summary>Gets the columns that the variable symbols name.</summary>
    internal DataSchema VariableSchema { get; }

    /// <summary>
    /// Gets the types of all columns that a formula can read, because a symbol from outside can read one that no variable
    /// symbol names. It is <see langword="null"/> if every column is one <see cref="double"/> per row.
    /// </summary>
    internal IReadOnlyDictionary<string, ExpressionType>? VariableTypes { get; }

    internal TypeTable Table => table.Value;

    /// <summary>
    /// Gets the types of all values if every value is one number and every function calculates with every number. It is empty
    /// if this is not so or nobody can tell, such as for a symbol that draws data of its own.
    /// </summary>
    internal ImmutableArray<ExpressionType> NumberTypes => numberTypes.Value;

    /// <summary>
    /// Whether a formula within the limits could need too many instructions or elements, if every value between its symbols is
    /// one number. The built-in functions need few and use each input once, so there is usually nothing to count.
    /// </summary>
    internal bool CanNeedTooMuch(int maximumLength, int maximumDepth)
    {
        if (growth.Value is not var (size, useCount))
            return false;

        // In the worst case, every function lies inside another one that repeats it. There may be many more elements than
        // instructions, so the smaller limit is enough for both.
        return maximumLength * size * Math.Pow(useCount, Math.Min(maximumLength, maximumDepth) - 1.0) > ExpressionCompiler.MaximumInstructionCount;
    }

    private ImmutableArray<ExpressionType> FindNumberTypes()
    {
        if (symbols.Any(TypeTable.HasOccurrenceData))
            return [];

        var inference = new TypeInference(VariableTypes);
        var types = VariableSchema.Columns.Select(column => new ExpressionType(column.DType, column.Shape)).Distinct().ToList();
        for (var knownCount = -1; knownCount < types.Count;)
        {
            if (types.Any(type => type.Shape.Rank != 0 || type.DType == DType.Boolean))
                return [];

            knownCount = types.Count;
            var candidates = Enumerable.Range(0, knownCount).ToArray();
            foreach (var symbol in symbols.Where(symbol => symbol is not VariableSymbol))
            {
                // A function with very many combinations counts as one that does not calculate with each of them.
                var search = new TypeCombinationSearch(inference, new TerminalNode(symbol), types, [.. Enumerable.Repeat(candidates, symbol.Arity)]);
                var results = search.Find(firstNew: 0, known: [], out var isComplete);
                if (!isComplete || results.Count < Math.Pow(knownCount, symbol.Arity))
                    return [];

                types.AddRange(results.Select(entry => entry.Result).Except(types).ToArray());
            }
        }

        return [.. types];
    }

    /// <summary>
    /// Finds how many instructions and elements a function needs itself at most, and how often it uses its inputs at most.
    /// Returns <see langword="null"/> if no function can emit just anything.
    /// </summary>
    private (double Size, double UseCount)? FindGrowth()
    {
        if (!symbols.OfType<FunctionSymbol>().Any(ExpressionCompiler.CanEmitAnything))
            return null;

        var inference = new TypeInference(VariableTypes);
        var (size, useCount) = (1.0, 1.0);
        foreach (var function in symbols.OfType<FunctionSymbol>())
        {
            // A function can calculate in another way with each type of number.
            foreach (var type in NumberTypes)
            {
                // Each operand of an operation could need a conversion as well.
                var ownSize = FindSize(function, type, inputInstructionCount: 0);
                size = Math.Max(size, ownSize * (1.0 + Math.Max(function.Arity, 3)));
                if (ExpressionCompiler.CanEmitAnything(function))
                    useCount = Math.Max(useCount, FindSize(function, type, inputInstructionCount: 1) - ownSize);
            }
        }

        return (size, useCount);

        double FindSize(FunctionSymbol function, ExpressionType type, int inputInstructionCount)
        {
            var input = new InferredValue(type, inputInstructionCount);
            inference.TryInfer(new TerminalNode(function), [.. Enumerable.Repeat(input, function.Arity)], out var value);
            return (double)value.InstructionCount + value.BufferLength;
        }
    }
}
