using System.Globalization;
using System.Runtime.CompilerServices;

namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Splits the productions of a grammar into steps and finds all mistakes in them.</summary>
internal sealed class GrammarReader
{
    private readonly List<string> problems = [];
    private readonly Dictionary<string, int> categoryByName = new(StringComparer.Ordinal);
    private readonly List<string> names = [];
    private readonly HashSet<string> definedNames = new(StringComparer.Ordinal);
    private readonly List<GrammarStep> steps = [];
    private readonly List<List<GrammarChoice>> choices = [];

    // Equal inner parts of patterns share one category.
    private readonly Dictionary<(NodePattern Pattern, ValueArray<int> Children), int> innerCategories = [];

    // Two patterns are the same alternative if they only differ in the starts of parameters. So every inner category has a
    // number that it shares with those that match the same formulas.
    private readonly Dictionary<(NodeKey Key, ValueArray<int> Children), int> meanings = [];
    private readonly List<int> meaningByCategory = [];
    private readonly HashSet<(int Category, int? Named, NodeKey Key, ValueArray<int> Children)> offered = [];

    private readonly Dictionary<string, ExpressionDraft> parameters = new(StringComparer.Ordinal);
    private readonly List<Symbol> symbols = [];
    private readonly List<string> undeclaredVariables = [];
    private int undeclaredPosition;

    internal GrammarReader(Nonterminal start, ValueArray<Production> productions)
    {
        FindOrAddCategory(start);
        foreach (var production in productions)
            Add(production);

        AddUndeclaredVariables();
        var problemCount = problems.Count;
        var orderedNames = OrderNames();
        FindMissingProductions();

        // Both of these mistakes already say why something never ends.
        if (problems.Count == problemCount && !CanEnd())
            problems.Add($"The start '{start.Name}' never ends in a formula, because every way leads to another nonterminal.");

        Result = new CompiledGrammar(
            [.. steps.Select(UseFinalSymbol)], [.. choices.Select(offered => offered.ToImmutableArray())], orderedNames,
            categoryByName.ToImmutableDictionary(StringComparer.Ordinal), symbols.ToValueArray());
    }

    internal IReadOnlyList<string> Problems => problems;

    /// <summary>Gets the grammar. It is only useful without problems.</summary>
    internal CompiledGrammar Result { get; }

    private void Add(Production production)
    {
        var (head, weight) = (production.Head.Name, production.Weight);
        var category = FindOrAddCategory(production.Head);
        definedNames.Add(head);
        if (!double.IsFinite(weight) || weight <= 0.0)
            problems.Add($"A production of '{head}' has the weight {weight.ToString(CultureInfo.InvariantCulture)}, which is not finite and positive.");

        var choice = production.Pattern is Nonterminal named
            ? new GrammarChoice(Step: null, FindOrAddCategory(named), weight)
            : new GrammarChoice(AddStep(category, production.Pattern, head), NamedCategory: null, weight);
        var (key, children) = choice.Step is int step ? GetMeaning(steps[step]) : default;
        if (!offered.Add((category, choice.NamedCategory, key, children)))
            problems.Add($"'{head}' has the same pattern more than once.");

        choices[category].Add(choice);
    }

    private (NodeKey, ValueArray<int>) GetMeaning(GrammarStep step)
    {
        return (step.Pattern.Key, step.Children.Select(child => meaningByCategory[child]).ToValueArray());
    }

    private int FindOrAddCategory(Nonterminal nonterminal)
    {
        if (categoryByName.TryGetValue(nonterminal.Name, out var known))
            return known;

        var category = AddCategory();
        categoryByName.Add(nonterminal.Name, category);
        names.Add(nonterminal.Name);
        meaningByCategory.Add(-1 - category);
        return category;
    }

    private int AddCategory()
    {
        choices.Add([]);
        return choices.Count - 1;
    }

    private int AddStep(int category, ExpressionDraft pattern, string head)
    {
        var node = ReadNode(pattern, head, out var inputs);
        steps.Add(new GrammarStep(category, node, [.. inputs.Select(input => FindOrAddInnerCategory(input, head))]));
        return steps.Count - 1;
    }

    private int FindOrAddInnerCategory(ExpressionDraft pattern, string head)
    {
        if (pattern is Nonterminal nonterminal)
            return FindOrAddCategory(nonterminal);

        // A pattern of thousands of terms is nested as deeply as it is long. A stack overflow would end the process. This
        // mistake is reported alone, because nothing below it has been read.
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw new ArgumentException($"A pattern of '{head}' is nested too deeply.");

        var node = ReadNode(pattern, head, out var inputs);
        ValueArray<int> children = [.. inputs.Select(input => FindOrAddInnerCategory(input, head))];
        if (innerCategories.TryGetValue((node, children), out var known))
            return known;

        var category = AddCategory();
        innerCategories.Add((node, children), category);
        var step = new GrammarStep(category, node, children.AsImmutableArray());
        var meaning = GetMeaning(step);
        meanings.TryAdd(meaning, category);
        meaningByCategory.Add(meanings[meaning]);
        steps.Add(step);
        choices[category].Add(new GrammarChoice(steps.Count - 1, NamedCategory: null, Weight: 1.0));
        return category;
    }

    /// <summary>Reads the root of a pattern.</summary>
    private NodePattern ReadNode(ExpressionDraft pattern, string head, out ValueArray<ExpressionDraft> inputs)
    {
        inputs = pattern switch
        {
            FunctionDraft function => function.Inputs,
            ValueDraft value => value.Inputs,
            _ => []
        };
        switch (pattern)
        {
            case VariableDraft { Symbol: VariableSymbol declared } variable:
                AddSymbol(declared);
                return NodePattern.CreateVariable(declared, variable);
            case VariableDraft variable:
                if (undeclaredVariables.Count == 0)
                    undeclaredPosition = symbols.Count;
                if (!undeclaredVariables.Contains(variable.Name))
                    undeclaredVariables.Add(variable.Name);
                return NodePattern.CreateVariable(new VariableSymbol([variable.Name]), variable);
            case ParameterDraft parameter:
                CheckSharedParameters(parameter.Symbol, parameter);
                AddSymbol(parameter.Symbol);
                return new NodePattern(parameter.Symbol, parameter);
            case ConstantDraft constant:
                AddSymbol(constant.Symbol);
                return new NodePattern(constant.Symbol, constant);
            case FunctionDraft function:
                // The inputs have categories of their own.
                var draft = function with { Inputs = [] };
                CheckSharedParameters(function.Symbol, draft);
                AddSymbol(function.Symbol);
                return new NodePattern(function.Symbol, draft);
            case ValueDraft value:
                var occurrence = value.CreateOccurrence(TypeTable.CreatePlaceholders(value.Inputs.Count));
                AddSymbol(occurrence.Symbol);
                return new NodePattern(occurrence.Symbol, value with { Inputs = [] }, occurrence);
            default:
                problems.Add($"A pattern of '{head}' uses an argument of a function definition, which has no value outside of it.");
                return new NodePattern(new ArgumentSymbol(0), pattern);
        }
    }

    private void CheckSharedParameters(Symbol symbol, ExpressionDraft draft)
    {
        foreach (var declaration in symbol.SharedDeclarations)
        {
            var name = declaration.ParameterName!;
            if (!parameters.TryAdd(name, draft) && !parameters[name].Equals(draft))
                problems.Add($"{ParameterDraft.DescribeDifference(name, parameters[name], draft)} Write it once and reuse the variable.");
        }
    }

    private void AddSymbol(Symbol symbol)
    {
        if (!symbols.Contains(symbol))
            symbols.Add(symbol);
    }

    /// <summary>Declares the variables that are only written by name, unless another pattern declares them.</summary>
    private void AddUndeclaredVariables()
    {
        var declared = symbols.OfType<VariableSymbol>().ToArray();
        foreach (var name in undeclaredVariables.Where(name => declared.Count(symbol => symbol.Variables.Contains(name)) > 1))
            problems.Add($"Several declarations have the variable '{name}'. Name the wanted one in the pattern.");

        var missing = undeclaredVariables.Where(name => !declared.Any(symbol => symbol.Variables.Contains(name))).ToArray();
        if (missing.Length > 0)
            symbols.Insert(undeclaredPosition, new VariableSymbol(missing));
    }

    private GrammarStep UseFinalSymbol(GrammarStep step)
    {
        if (step.Pattern.Draft is not VariableDraft { Symbol: null } variable)
            return step;

        var symbol = symbols.OfType<VariableSymbol>().First(symbol => symbol.Variables.Contains(variable.Name));
        return step with { Pattern = NodePattern.CreateVariable(symbol, variable) };
    }

    private void FindMissingProductions()
    {
        var missing = names.Where(name => !definedNames.Contains(name)).ToArray();
        if (missing.Length > 0)
            problems.Add($"There is no production for {string.Join(", ", missing.Select(name => $"'{name}'"))}.");
    }

    /// <summary>Orders the names so that all pairs of a named category come before those that name it, and finds circles.</summary>
    private ImmutableArray<(int Category, int Named)> OrderNames()
    {
        var named = choices.ConvertAll(offered => offered.Select(choice => choice.NamedCategory).OfType<int>().Distinct().ToArray());
        var namedBy = named.Index()
            .SelectMany(entry => entry.Item, (entry, target) => (Category: entry.Index, Named: target))
            .ToLookup(pair => pair.Named, pair => pair.Category);
        int[] openCounts = [.. named.Select(targets => targets.Length)];
        var ready = new Queue<int>(Enumerable.Range(0, named.Count).Where(category => openCounts[category] == 0));
        var ordered = ImmutableArray.CreateBuilder<(int, int)>();
        while (ready.TryDequeue(out var category))
        {
            ordered.AddRange(named[category].Select(target => (category, target)));
            foreach (var user in namedBy[category])
            {
                openCounts[user]--;
                if (openCounts[user] == 0)
                    ready.Enqueue(user);
            }
        }

        // Whatever is still open leads into a circle. Two categories are part of the same circles if each leads to the other.
        var reachable = Enumerable.Range(0, named.Count).Where(category => openCounts[category] > 0).ToDictionary(category => category, FindReachable);
        foreach (var circle in reachable.Keys
            .Where(category => reachable[category].Contains(category))
            .GroupBy(category => reachable[category].Where(other => reachable.GetValueOrDefault(other)?.Contains(category) == true).Min()))
        {
            problems.Add($"These nonterminals only name each other in a circle: {string.Join(", ", circle.Select(DescribeCategory))}.");
        }

        return ordered.ToImmutable();

        HashSet<int> FindReachable(int start)
        {
            var found = new HashSet<int>();
            var open = new Stack<int>(named[start]);
            while (open.TryPop(out var category))
            {
                if (!found.Add(category))
                    continue;

                foreach (var target in named[category])
                    open.Push(target);
            }

            return found;
        }
    }

    // Only nonterminals name others.
    private string DescribeCategory(int category) => $"'{names.First(name => categoryByName[name] == category)}'";

    /// <summary>Finds out whether the start has at least one formula.</summary>
    private bool CanEnd()
    {
        var canEnd = new bool[choices.Count];
        var ways = choices.Index()
            .SelectMany(entry => entry.Item, (entry, choice) => (Category: entry.Index, Needed: FindNeededCategories(choice)))
            .ToArray();
        var users = ways
            .SelectMany(way => way.Needed, (way, needed) => (Needed: needed, Way: way))
            .ToLookup(entry => entry.Needed, entry => entry.Way);
        var open = new Queue<(int Category, int[] Needed)>(ways);

        while (open.TryDequeue(out var way))
        {
            if (canEnd[way.Category] || !Array.TrueForAll(way.Needed, category => canEnd[category]))
                continue;

            canEnd[way.Category] = true;
            foreach (var user in users[way.Category])
                open.Enqueue(user);
        }

        return canEnd[CompiledGrammar.StartCategory];

        int[] FindNeededCategories(GrammarChoice choice)
        {
            return choice.Step is int step ? [.. steps[step].Children.Distinct()] : [choice.NamedCategory!.Value];
        }
    }
}
