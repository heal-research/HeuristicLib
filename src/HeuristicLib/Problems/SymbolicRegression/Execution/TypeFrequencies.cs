namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>How often random formulas have each type, by the weights of the symbols and variables.</summary>
/// <remarks>A type that only variables without a chance have is never expected, although it is possible.</remarks>
internal sealed class TypeFrequencies
{
    // One entry for each depth, until a larger one adds no type. Each has one number for every type.
    private readonly List<double[]> levels = [];

    internal TypeFrequencies(ExpressionTreeSearchSpace searchSpace)
    {
        var table = searchSpace.Types.Table;
        var symbols = searchSpace.Symbols;
        var inference = new TypeInference(searchSpace.Types.VariableTypes);
        do
        {
            // The weights only count among the symbols that are possible at this depth.
            var possible = symbols.Index()
                .Select(entry => (entry.Index, Chances: FindChances(entry.Item, table.Combinations[entry.Index])))
                .Where(entry => entry.Chances.Sum() > 0.0)
                .ToArray();
            var weights = searchSpace.SelectionWeights;
            var symbolChances = new WeightedIndexSampler(possible.Length, weights.IsEmpty ? null : [.. possible.Select(entry => weights[entry.Index])]).GetProbabilities();

            var level = new double[table.Types.Count];
            foreach (var ((symbolIndex, chances), symbolChance) in possible.Zip(symbolChances))
            {
                var total = chances.Sum();
                foreach (var (combination, chance) in table.Combinations[symbolIndex].Zip(chances))
                    level[combination.Result] += symbolChance * chance / total;
            }

            // Very different weights can leave no chance for a type that a smaller depth has. A child can still need it.
            if (levels.Count > 0)
                level = [.. level.Zip(levels[^1], (chance, previous) => chance > 0.0 ? chance : previous)];

            levels.Add(level);
        }
        while (levels.Count == 1 || CountPossible(levels[^1]) > CountPossible(levels[^2]));

        double[] FindChances(Symbol symbol, ImmutableArray<TypeCombination> combinations)
        {
            if (symbol is not VariableSymbol variable)
                return [.. combinations.Select(combination => GetChance(levels.Count, combination.Children))];

            var chances = new WeightedIndexSampler(variable.Variables.Count, variable.SelectionWeights).GetProbabilities();
            var byType = variable.Variables.Zip(chances).ToLookup(entry => inference.FindVariableType(entry.First), entry => entry.Second);
            return [.. combinations.Select(combination => byType[table.Types[combination.Result]].Sum())];
        }

        static int CountPossible(double[] level) => level.Count(chance => chance > 0.0);
    }

    /// <summary>Returns the chance that random formulas within a depth have these types.</summary>
    internal double GetChance(int depth, ValueArray<int> formulaTypes)
    {
        if (depth == 0)
            return formulaTypes.IsEmpty ? 1.0 : 0.0;

        var level = levels[Math.Min(depth, levels.Count) - 1];
        var chance = 1.0;
        foreach (var type in formulaTypes)
            chance *= level[type];

        return chance;
    }
}
