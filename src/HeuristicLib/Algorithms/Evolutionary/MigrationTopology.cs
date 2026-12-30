using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib.Evolutionary;

/// <summary>Sets between which islands of an <see cref="IslandGeneticAlgorithm{TCandidate}"/> candidates migrate.</summary>
/// <remarks>
/// Derive from this record for a topology of your own. It is a configuration value, so it holds no run data and returns the
/// same islands for the same arguments.
/// </remarks>
public abstract record MigrationTopology : IConfigurationNode
{
    /// <summary>Returns the islands whose emigrants arrive at <paramref name="island"/>, in the order in which they arrive.</summary>
    /// <param name="island">The zero-based index of the receiving island.</param>
    /// <param name="numberOfIslands">The number of islands in the run.</param>
    /// <remarks>
    /// The expected indices are from zero to below <paramref name="numberOfIslands"/>, each at most once and without
    /// <paramref name="island"/> itself. An empty list means that no candidates arrive. A repeated index delivers the same
    /// emigrants again, and the island's own index delivers copies of its own, so the island can then hold a candidate more
    /// than once.
    /// <para>
    /// Validation of the algorithm calls this method for every island and rejects an index of an island that does not
    /// exist. A topology that supports only some numbers of islands, such as a grid, throws an
    /// <see cref="ArgumentException"/> for the others. That exception leaves validation instead of its report.
    /// </para>
    /// </remarks>
    public abstract IReadOnlyList<int> GetSources(int island, int numberOfIslands);

    /// <inheritdoc/>
    public virtual IReadOnlyList<IParameter> GetParameters() => [];

    /// <inheritdoc cref="RingMigrationTopology"/>
    public static MigrationTopology Ring { get; } = new RingMigrationTopology();

    /// <inheritdoc cref="FullyConnectedMigrationTopology"/>
    public static MigrationTopology FullyConnected { get; } = new FullyConnectedMigrationTopology();
}

/// <summary>Each island receives the emigrants of the island before it, and the first island those of the last.</summary>
[Configuration("RingMigrationTopology")]
public sealed record RingMigrationTopology : MigrationTopology
{
    public override IReadOnlyList<int> GetSources(int island, int numberOfIslands)
    {
        if (numberOfIslands < 2)
            return [];

        return [island == 0 ? numberOfIslands - 1 : island - 1];
    }
}

/// <summary>Each island receives the emigrants of every other island.</summary>
[Configuration("FullyConnectedMigrationTopology")]
public sealed record FullyConnectedMigrationTopology : MigrationTopology
{
    public override IReadOnlyList<int> GetSources(int island, int numberOfIslands)
    {
        return [.. Enumerable.Range(0, numberOfIslands).Where(source => source != island)];
    }
}
