using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>One value for one setting of a candidate.</summary>
internal sealed class GridChoice(
    ParameterPath path, Value value, GridChoice? owner, ValidationLocation dimension, ValidationLocation source)
{
    /// <summary>The setting, as a path from the root of the candidate.</summary>
    internal ParameterPath Path { get; } = path;

    internal Value Value { get; } = value;

    /// <summary>The choice of the configuration whose own grid varies the setting, if there is one.</summary>
    internal GridChoice? Owner { get; } = owner;

    /// <summary>Where the grid document names the setting.</summary>
    internal ValidationLocation Dimension { get; } = dimension;

    /// <summary>Where the grid document states the value.</summary>
    internal ValidationLocation Source { get; } = source;
}

/// <summary>One combination applied to its prototype, with the place in the grid document that each setting comes from.</summary>
internal sealed class GridCandidate
{
    private readonly ImmutableArray<GridChoice> settings;
    // The varied settings by the place of their value in the candidate's document.
    private readonly Dictionary<ValidationLocation, GridChoice> targets;
    private readonly ValidationLocation grid;
    private readonly string? definition;

    // Where the prototype is stated.
    private ValidationLocation Origin => definition is null ? grid : ConfigurationDocument.DefinitionLocation(definition);

    private GridCandidate(ConfigurationDocument document, ImmutableArray<GridChoice> settings,
        Dictionary<ValidationLocation, GridChoice> targets, ValidationLocation grid, string? definition,
        ValueArray<ValidationDiagnostic> findings)
    {
        Document = document;
        this.settings = settings;
        this.targets = targets;
        this.grid = grid;
        this.definition = definition;
        Findings = findings;
    }

    internal ConfigurationDocument Document { get; }

    internal ValueArray<ValidationDiagnostic> Findings { get; }

    internal ValueArray<(string Path, Value Value)> Settings => settings.Select(choice => (choice.Path.Text, choice.Value)).ToValueArray();

    /// <summary>Applies the choices to the prototype.</summary>
    /// <param name="document">The prototype and the definitions that it can refer to.</param>
    /// <param name="choices">The varied settings, each after the configuration that contains it.</param>
    /// <param name="grid">The place of the grid.</param>
    /// <param name="definition">The definition that the grid refers to as its prototype, if any.</param>
    internal static GridCandidate Create(
        ConfigurationDocument document, IReadOnlyList<GridChoice> choices, ValidationLocation grid, string? definition)
    {
        var targets = new Dictionary<ValidationLocation, GridChoice>();
        var findings = new List<ValidationDiagnostic>();
        var failed = new HashSet<GridChoice>();
        // Each varied setting and the places that hold it. Setting one of these places again would discard the value.
        var holders = new Dictionary<ValidationLocation, GridChoice>();
        foreach (var choice in choices)
        {
            // The settings inside a configuration that could not be placed fail for the same reason.
            if (choice.Owner is not null && failed.Contains(choice.Owner))
            {
                failed.Add(choice);
            }
            else if (document.FindLocation(choice.Path) is not ValidationLocation target)
            {
                failed.Add(choice);
                findings.Add(new(ConfigurationCodes.UnknownPath, choice.Dimension,
                    "does not lead to a setting of a configuration that the document states. A default is not stated."));
            }
            else if (holders.TryGetValue(target, out var earlier))
            {
                failed.Add(choice);
                findings.Add(new(ConfigurationCodes.OverwrittenSetting, choice.Dimension,
                    $"replaces the value that {earlier.Dimension} sets."));
            }
            else
            {
                document = document.WithParameterValue(choice.Path, choice.Value);
                targets.Add(target, choice);
                for (var place = target; place.Segments.Count > 0; place = place.Parent)
                    holders.TryAdd(place, choice);
            }
        }
        // Through a shared definition, a later value can replace a configuration on the way to an earlier one.
        findings.AddRange(targets
            .Where(target => document.FindLocation(target.Value.Path) != target.Key)
            .Select(target => new ValidationDiagnostic(ConfigurationCodes.OverwrittenSetting, target.Value.Dimension,
                "no longer leads to the value that it sets, because another varied setting replaces a configuration on the way.")));
        return new(document.WithUsedDefinitions(), [.. choices.Where(choice => !failed.Contains(choice))], targets, grid, definition,
            findings.ToValueArray());
    }

    /// <summary>Whether the configuration refers to the definition that it is a changed copy of, which is a cycle.</summary>
    internal bool ContainsOwnDefinition => definition is not null && Document.Definitions.ContainsKey(definition);

    /// <summary>Reports missing definitions and cycles, also one that leads back to the definition that the grid refers to.</summary>
    internal ValidationReport ValidateReferences() => Document.ValidateReferences(definition);

    /// <summary>Moves a finding of the candidate's document to the place in the grid document that caused it.</summary>
    internal ValidationDiagnostic Locate(ValidationDiagnostic finding)
    {
        for (var target = finding.Location; target.Segments.Count > 0; target = target.Parent)
        {
            if (!targets.TryGetValue(target, out var choice))
                continue;
            // An undeclared name is at fault itself, and not one of its values.
            return finding with
            {
                Location = finding.Code == ConfigurationCodes.UnknownInput && finding.Location == target
                    ? choice.Dimension
                    : finding.Location.Rebase(target, choice.Source)
            };
        }
        var root = ConfigurationDocument.RootLocation;
        return finding.Location.StartsWith(root)
            ? finding with { Location = finding.Location.Rebase(root, Origin) }
            : finding;
    }

    /// <summary>Moves a finding of the constructed configuration to the place in the grid document that caused it.</summary>
    internal ValidationDiagnostic LocateInGraph(ValidationDiagnostic finding)
    {
        // This finding is about the report itself.
        if (finding.Code == ValidationCodes.OmittedFindings)
            return finding;
        var location = ConfigurationDocument.RootLocation;
        Value? value = Document.Root;
        foreach (var segment in finding.Location.Segments)
        {
            if (value is Value.Reference link)
            {
                location = ConfigurationDocument.DefinitionLocation(link.Id);
                value = Document.Definitions[link.Id];
            }
            location = new([.. location.Segments, segment]);
            value = (value, segment) switch
            {
                (ConfigurationDefinition owner, ValidationSegment.Name name)
                    when owner.Parameters.TryGetValue(name.Value, out var input) => input,
                (Value.Sequence list, ValidationSegment.Index index) when index.Value < list.Items.Count => list.Items[index.Value],
                _ => null
            };
        }
        // These findings are about the configuration itself. Any other can be about the setting that refers to it.
        if (value is Value.Reference shared && finding.Code is ValidationCodes.InvalidConfiguration
            or ValidationCodes.UnsupportedExecution or ValidationCodes.IncompatibleInvariant)
            location = ConfigurationDocument.DefinitionLocation(shared.Id);
        return Locate(finding with { Location = location });
    }

    public override string ToString()
    {
        return string.Join(", ", settings
            .Select(choice => $"{choice.Path} from {choice.Source}")
            .Prepend(Origin.ToString()));
    }
}
