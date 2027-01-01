using Dimension = HEAL.HeuristicLib.Configuration.ConfigurationGridDimension;
using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>Counts the candidates of a grid document and creates them one at a time.</summary>
internal sealed class ConfigurationGridExpansion
{
    private readonly ConfigurationGridDocument document;
    private readonly List<ValidationDiagnostic> findings = [];
    private ImmutableArray<Combinations> grids = [];

    private ConfigurationGridExpansion(ConfigurationGridDocument document)
    {
        this.document = document;
    }

    /// <summary>What is wrong with the grids themselves. There are candidates only without such a finding.</summary>
    internal ValueArray<ValidationDiagnostic> Findings { get; private set; }

    internal static ConfigurationGridExpansion Of(ConfigurationGridDocument document)
    {
        var expansion = new ConfigurationGridExpansion(document);
        if (document.Version != ConfigurationDocument.CurrentVersion)
        {
            expansion.Report(ConfigurationCodes.UnsupportedVersion, ValidationLocation.Empty.Then("version"),
                ConfigurationDocument.NewerVersion(document.Version));
        }
        else if (expansion.Alternatives(document.Grids, Grids, expansion.OfGrid) is OneOf all)
        {
            expansion.grids = all.Items;
        }
        expansion.Findings = expansion.findings.ToValueArray();
        return expansion;
    }

    private static ValidationLocation Grids { get; } = ValidationLocation.Empty.Then("grids");

    /// <summary>The candidates in order. One with findings has a setting that cannot be varied.</summary>
    internal IEnumerable<GridCandidate> Candidates()
    {
        for (var i = 0; i < grids.Length; i++)
        {
            var prototype = document.Grids[i].Prototype;
            var definition = (prototype as Value.Reference)?.Id;
            var root = definition is null ? (ConfigurationDefinition)prototype : document.Definitions[definition];
            var draft = new ConfigurationDocument(root, document.Definitions);
            for (var position = 0; position < grids[i].Count; position++)
            {
                var choices = new List<GridChoice>();
                grids[i].Collect(position, choices);
                yield return GridCandidate.Create(draft, choices, Grids.At(i), definition);
            }
        }
    }

    private Combinations? OfGrid(ConfigurationGrid grid, ValidationLocation location)
    {
        if (grid.Prototype is Value.Reference link && !document.Definitions.ContainsKey(link.Id))
            Report(ConfigurationCodes.MissingReference, location, $"Missing definition '{link.Id}'.");
        return OfValue(grid, null, location);
    }

    private Combinations? OfValue(ConfigurationGrid grid, GridChoice? owner, ValidationLocation location)
    {
        var vary = location.Then("vary");
        return grid.Vary.Count switch
        {
            0 => Combinations.One,
            1 when !grid.IsVaryList => OfMap(grid.Vary[0], owner, vary),
            _ => Alternatives(grid.Vary, vary, (map, at) => OfMap(map, owner, at))
        };
    }

    // Returns null once there are too many candidates. That finding ends the search for others, so it bounds the work.
    private Combinations? Alternatives<T>(
        ValueArray<T> items, ValidationLocation location, Func<T, ValidationLocation, Combinations?> expand)
    {
        var alternatives = ImmutableArray.CreateBuilder<Combinations>();
        var count = 0;
        for (var i = 0; i < items.Count; i++)
        {
            if (expand(items[i], location.At(i)) is not Combinations next)
                return null;
            count += next.Count;
            if (count > ConfigurationLimits.Candidates)
                return ReportExcess(location);
            alternatives.Add(next);
        }
        return new OneOf(count, alternatives.ToImmutable());
    }

    // An ordinal order puts a configuration before the settings inside it.
    private Combinations? OfMap(ValueMap<string, Dimension> map, GridChoice? owner, ValidationLocation location)
    {
        var dimensions = ImmutableArray.CreateBuilder<Combinations>();
        var count = 1;
        foreach (var (text, dimension) in map.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            var at = location.AtKey(text);
            if (ReadPath(text, owner, at) is not ParameterPath path)
                continue;
            if (OfDimension(dimension, path, owner, at) is not Combinations next)
                return null;
            if ((long)count * next.Count > ConfigurationLimits.Candidates)
                return ReportExcess(location);
            count *= next.Count;
            dimensions.Add(next);
        }
        return new AllOf(count, dimensions.ToImmutable());
    }

    private ParameterPath? ReadPath(string text, GridChoice? owner, ValidationLocation location)
    {
        ParameterPath path;
        try
        {
            path = owner is null ? ParameterPath.Parse(text) : owner.Path.Then(text);
        }
        catch (ArgumentException)
        {
            Report(ConfigurationCodes.UnknownPath, location,
                "is not a parameter path such as 'Selector.TournamentSize' or 'Algorithms[1].PopulationSize'.");
            return null;
        }
        if (path.Steps.Count <= ConfigurationLimits.Depth)
            return path;
        Report(ConfigurationCodes.ExcessiveDepth, location, $"leads through more than {ConfigurationLimits.Depth} nested configurations.");
        return null;
    }

    private Combinations? OfDimension(Dimension dimension, ParameterPath path, GridChoice? owner, ValidationLocation location)
    {
        switch (dimension)
        {
            case Dimension.Linear linear:
                return OfSequence(NumberSequence.Linear(linear.Start, linear.Stop, linear.Step), "linear");
            case Dimension.Geometric geometric:
                return OfSequence(NumberSequence.Geometric(geometric.Start, geometric.Stop, geometric.Factor), "geometric");
            case Dimension.List { Values.IsEmpty: true }:
                Report(ConfigurationCodes.InvalidDimension, location, "supply at least one value.");
                return Combinations.One;
            case Dimension.List list:
                return Alternatives(list.Values, location, (value, at) =>
                {
                    var choice = new GridChoice(path, value.Prototype, owner, location, at);
                    return OfValue(value, choice, at) is Combinations inside ? new Chosen(choice, inside) : null;
                });
            default:
                throw new InvalidOperationException("Unsupported dimension.");
        }

        Combinations? OfSequence((IReadOnlyList<Value> Values, string? Error) sequence, string kind)
        {
            var at = location.Then(kind);
            if (sequence.Error is not null)
                Report(ConfigurationCodes.InvalidDimension, at, sequence.Error);
            if (sequence.Values.Count > ConfigurationLimits.Candidates)
                return ReportExcess(at);
            // With an error, the values still count, so that many long sequences exceed the limit together.
            return new OneOf(Math.Max(sequence.Values.Count, 1),
                [.. sequence.Values.Select(value => new Chosen(new GridChoice(path, value, owner, location, at), Combinations.One))]);
        }
    }

    private Combinations? ReportExcess(ValidationLocation location)
    {
        Report(ConfigurationCodes.ExcessiveSize, location,
            $"gives more than {ConfigurationLimits.Candidates} candidates. Vary fewer settings or list fewer values.");
        return null;
    }

    private void Report(string code, ValidationLocation location, string message) => findings.Add(new(code, location, message));

    /// <summary>A number of combinations, each of which is a list of choices.</summary>
    private abstract class Combinations(int count)
    {
        public static Combinations One { get; } = new AllOf(1, []);

        public int Count { get; } = count;

        /// <summary>Adds the choices of the combination at a position below <see cref="Count"/>.</summary>
        public abstract void Collect(int position, List<GridChoice> choices);
    }

    private sealed class Chosen(GridChoice choice, Combinations inside) : Combinations(inside.Count)
    {
        public override void Collect(int position, List<GridChoice> choices)
        {
            choices.Add(choice);
            inside.Collect(position, choices);
        }
    }

    private sealed class OneOf(int count, ImmutableArray<Combinations> items) : Combinations(count)
    {
        public ImmutableArray<Combinations> Items { get; } = items;

        public override void Collect(int position, List<GridChoice> choices)
        {
            foreach (var item in Items)
            {
                if (position < item.Count)
                {
                    item.Collect(position, choices);
                    return;
                }
                position -= item.Count;
            }
        }
    }

    // The last item changes fastest.
    private sealed class AllOf(int count, ImmutableArray<Combinations> items) : Combinations(count)
    {
        public override void Collect(int position, List<GridChoice> choices)
        {
            var stride = Count;
            foreach (var item in items)
            {
                stride /= item.Count;
                item.Collect(position / stride, choices);
                position %= stride;
            }
        }
    }
}
