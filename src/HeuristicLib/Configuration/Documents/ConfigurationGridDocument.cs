using Value = HEAL.HeuristicLib.Configuration.ConfigurationValue;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>An experiment as data: grids of configurations, the definitions they share, the repetitions and the random seed.</summary>
/// <remarks>
/// <see cref="ConfigurationCatalog.BuildGrid{T}"/> turns the grids into parameter candidates. The program passes the
/// repetitions, the seed and the stream setting on to its experiment, because a catalog does not run anything.
/// </remarks>
public sealed record ConfigurationGridDocument
{
    /// <summary>The grids, whose candidates follow each other in this order.</summary>
    public ValueArray<ConfigurationGrid> Grids { get; }

    /// <summary>Named definitions that every grid can refer to. A candidate keeps those that it uses.</summary>
    /// <exception cref="ArgumentException">An identifier is blank.</exception>
    public ValueMap<string, ConfigurationDefinition> Definitions
    {
        get;
        init
        {
            foreach (var (id, _) in value)
                ArgumentException.ThrowIfNullOrWhiteSpace(id);
            field = value;
        }
    }

    /// <summary>The number of times each candidate runs on each problem.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than one.</exception>
    public int Repetitions
    {
        get;
        init
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 1;

    /// <summary>The seed of the experiment, or null when the program chooses one.</summary>
    public ulong? Seed { get; init; }

    /// <summary>Whether all candidates start from the same random stream for a given problem and repetition.</summary>
    public bool ShareRandomStreams { get; init; } = true;

    public int Version { get; }

    /// <exception cref="ArgumentException">There is no grid, or a grid is neither a definition nor a reference.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The version is less than one.</exception>
    public ConfigurationGridDocument(ValueArray<ConfigurationGrid> grids, int version = ConfigurationDocument.CurrentVersion)
    {
        if (grids.IsEmpty)
            throw new ArgumentException("Supply at least one grid.", nameof(grids));
        if (grids.Any(grid => !grid.IsConfiguration))
            throw new ArgumentException("The prototype of a grid must be a definition or a reference.", nameof(grids));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);
        Grids = grids;
        Version = version;
    }
}

/// <summary>A value and the settings to vary inside it.</summary>
/// <remarks>
/// The value of a whole grid is a definition or a reference to one. In a list of values it can also be a number, a text or
/// any other value, which has no settings to vary.
/// </remarks>
public sealed record ConfigurationGrid
{
    /// <summary>The value to which each combination applies.</summary>
    public ConfigurationValue Prototype { get; }

    /// <summary>Alternative maps from parameter path to dimension. Each map stands for all combinations of its dimensions.</summary>
    /// <remarks>
    /// A path starts at the prototype, such as <c>Selector.TournamentSize</c>. Without a map, the prototype is the only
    /// candidate. Several maps vary settings together that belong together, such as population size and generations.
    /// A document that lists a single map is not equal to one that states the map directly, because the places of findings differ.
    /// </remarks>
    public ValueArray<ValueMap<string, ConfigurationGridDimension>> Vary { get; }

    internal bool IsConfiguration => Prototype is ConfigurationDefinition or Value.Reference;

    /// <summary>Whether a single map is written as a list, which the locations of its settings show.</summary>
    internal bool IsVaryList { get; init; }

    /// <exception cref="ArgumentException">A path is blank, or a value without settings varies some.</exception>
    public ConfigurationGrid(ConfigurationValue prototype, ValueArray<ValueMap<string, ConfigurationGridDimension>> vary = default)
    {
        Prototype = prototype;
        Vary = vary;
        if (!vary.IsEmpty && !IsConfiguration)
            throw new ArgumentException("Only a definition or a reference has settings to vary.", nameof(vary));
        foreach (var (path, _) in vary.SelectMany(map => map))
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
    }
}

/// <summary>The values that one setting takes in turn.</summary>
public abstract record ConfigurationGridDimension
{
    private protected ConfigurationGridDimension() { }

    /// <summary>Values in the order in which they are tried. A configuration among them can have settings of its own to vary.</summary>
    public sealed record List(ValueArray<ConfigurationGrid> Values) : ConfigurationGridDimension;

    /// <summary>The numbers from start to stop, each larger or smaller than the one before by the step.</summary>
    /// <remarks>
    /// The sequence includes the stop and must reach it exactly. Its values are those a person would list, such as 0.3 and
    /// not 0.30000000000000004. Three integers give integers, and otherwise all values are real.
    /// </remarks>
    public sealed record Linear(ConfigurationValue Start, ConfigurationValue Stop, ConfigurationValue Step) : ConfigurationGridDimension;

    /// <summary>The numbers from start to stop, each the product of the one before and the factor.</summary>
    /// <remarks>
    /// The sequence includes the stop and must reach it, if necessary by rounding to a real number. Its values are those a
    /// person would list. Three integers give integers, and otherwise all values are real.
    /// </remarks>
    public sealed record Geometric(ConfigurationValue Start, ConfigurationValue Stop, ConfigurationValue Factor)
        : ConfigurationGridDimension;
}
