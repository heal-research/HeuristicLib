using static HEAL.HeuristicLib.SymbolicRegression.ExpressionDraft;

namespace HEAL.HeuristicLib.Tests.SymbolicRegression.Categories;

/// <summary>
/// Writes random formulas twice: with categories, and with one column of zeros and ones for each category. The second form uses
/// nothing that the library knows about categories, so it gives the expected results for the first one.
/// </summary>
internal sealed class IndicatorFormulas
{
    private readonly System.Random random;
    private readonly Dictionary<string, (ExpressionDraft ByCategory, ExpressionDraft ByIndicator)> named = new(StringComparer.Ordinal);

    internal IndicatorFormulas(int seed, int rowCount)
    {
        random = new System.Random(seed);
        string[][] categories = [["a", "b", "c", "d"], ["a", "b"]];
        List<Series> columns = [CreateNumbers("x", rowCount), CreateNumbers("z", rowCount)];
        foreach (var (index, names) in categories.Index())
        {
            var column = $"c{index}";
            string[] values = [.. Enumerable.Range(0, rowCount).Select(_ => names[random.Next(names.Length)])];

            // The table numbers the categories in another order than the formula.
            columns.Add(new CategoricalSeries(column, values, [.. names.Reverse()]));
            columns.AddRange(names.Select(name => new Series<double>(GetIndicator(column, name), values.Select(value => value == name ? 1.0 : 0.0))));
            Columns.Add(new ColumnSchema(column, names));
        }

        Table = new DataFrame(columns);
    }

    internal DataFrame Table { get; }

    internal List<ColumnSchema> Columns { get; } = [];

    /// <summary>Returns the same random formula in both forms, with the same random value for each number.</summary>
    internal (ExpressionTree ByCategory, ExpressionTree ByIndicator) CreateFormula()
    {
        named.Clear();
        var (byCategory, byIndicator) = Create(depth: 4);
        var (first, second) = (byCategory.Build(), byIndicator.Build());
        double[] values = [.. first.GetParameters().Select(_ => Draw())];
        return (first.WithParameterValues(values), second.WithParameterValues(values));
    }

    private (ExpressionDraft ByCategory, ExpressionDraft ByIndicator) Create(int depth)
    {
        if (depth == 0 || random.Next(6) == 0)
            return CreateTerminal();

        var (left, leftIndicator) = Create(depth - 1);
        switch (random.Next(8))
        {
            case 0:
                return (Sin(left), Sin(leftIndicator));
            case 1:
                return (Tanh(left), Tanh(leftIndicator));
            case 2:
                return CreateSwitch(left, leftIndicator, depth);
            case 3:
                var (other, otherIndicator) = Create(depth - 1);
                return (If(Variable("x") > Constant(0.0), left, other), If(Variable("x") > Constant(0.0), leftIndicator, otherIndicator));
            default:
                var (right, rightIndicator) = Create(depth - 1);
                return random.Next(3) switch
                {
                    0 => (left * right, leftIndicator * rightIndicator),
                    1 => (left - right, leftIndicator - rightIndicator),
                    _ => (left + right, leftIndicator + rightIndicator)
                };
        }
    }

    private (ExpressionDraft ByCategory, ExpressionDraft ByIndicator) CreateSwitch(ExpressionDraft otherwise, ExpressionDraft otherwiseIndicator, int depth)
    {
        var column = Columns[random.Next(Columns.Count)];
        string[] listed = [.. column.Categories.Where(_ => random.Next(3) > 0).DefaultIfEmpty(column.Categories[0])];
        var values = Array.ConvertAll(listed, category => (Category: category, Value: Create(depth - 1)));

        // The other form asks for one category after the other.
        return (
            Switch(Variable(column.Name), [.. values.Select(entry => (entry.Category, entry.Value.ByCategory))], otherwise),
            values.Reverse().Aggregate(
                otherwiseIndicator,
                (rest, entry) => If(Variable(GetIndicator(column.Name, entry.Category)) > Constant(0.5), entry.Value.ByIndicator, rest)));
    }

    private (ExpressionDraft ByCategory, ExpressionDraft ByIndicator) CreateTerminal()
    {
        var column = Columns[random.Next(Columns.Count)];
        switch (random.Next(6))
        {
            case 0:
                return (Variable("x"), Variable("x"));
            case 1:
                return (Variable("z"), Variable("z"));
            case 2:
                return (Parameter(0.0), Parameter(0.0));
            case 3:
                (string Category, double Value)[] constants = [.. column.Categories.Select(category => (category, Draw()))];
                return (Constant(by: column, constants), CreateSum(column, category => Constant(constants.Single(entry => entry.Category == category).Value)));
            case 4:
                var name = $"p_{column.Name}";
                if (!named.TryGetValue(name, out var terminal))
                {
                    terminal = (Parameter(name, by: column, start: 0.0), CreateSum(column, category => Parameter($"{name}_{category}", 0.0)));
                    named.Add(name, terminal);
                }

                return terminal;
            default:
                return (Parameter(by: column, start: 0.0), CreateSum(column, _ => Parameter(0.0)));
        }
    }

    internal static ExpressionDraft CreateSum(ColumnSchema column, Func<string, ExpressionDraft> createNumber)
    {
        return column.Categories.Select(category => createNumber(category) * Variable(GetIndicator(column.Name, category))).Aggregate((sum, term) => sum + term);
    }

    private static string GetIndicator(string column, string category) => $"{column}_{category}";

    private Series<double> CreateNumbers(string name, int rowCount) => new(name, Enumerable.Range(0, rowCount).Select(_ => Draw()));

    internal double Draw() => (random.NextDouble() * 3.0) - 1.5;
}
