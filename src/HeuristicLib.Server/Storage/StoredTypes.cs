using HEAL.HeuristicLib.Worker;

namespace HEAL.HeuristicLib.Server;

// The rows of the database.

/// <summary>A run and where it stands.</summary>
public sealed class StoredRun
{
    public Guid Id { get; set; }

    public Guid? BatchId { get; set; }

    public required string Owner { get; set; }

    public required string Project { get; set; }

    public required string ImageId { get; set; }

    public required string Problem { get; set; }

    /// <summary>The <see cref="StoredDocument"/> with the configuration.</summary>
    public required string ConfigurationHash { get; set; }

    /// <summary>The <see cref="StoredDocument"/> with the data of the problem.</summary>
    public string? DataHash { get; set; }

    /// <summary>The <see cref="StoredDocument"/> with the report on a rejected configuration.</summary>
    public string? ReportHash { get; set; }

    public int Seed { get; set; }

    public string? Labels { get; set; }

    public RunPriority Priority { get; set; }

    public double Cores { get; set; }

    public int MemoryMegabytes { get; set; }

    public double MaximumSeconds { get; set; }

    public RunStatus Status { get; set; }

    public string? Message { get; set; }

    /// <summary>The objective values of the best solution as a JSON array.</summary>
    public string? Quality { get; set; }

    /// <summary>Counts the programs that started on the run. Only the latest one can send results.</summary>
    public int Attempt { get; set; }

    /// <summary>What the program of this attempt sent as its key, to recognize a repeated request.</summary>
    public string? AttemptKey { get; set; }

    /// <summary>The number of the last batch of messages of this attempt.</summary>
    public int Sequence { get; set; }

    /// <summary>Counts how often the server handed the run to the platform.</summary>
    public int Launches { get; set; }

    /// <summary>Counts how often in a row no program started after that.</summary>
    public int FailedLaunches { get; set; }

    /// <summary>The attempts that do not count, because a user restarted the run or the platform interrupted it.</summary>
    public int ForgivenAttempts { get; set; }

    public string? TokenHash { get; set; }

    public DateTime Created { get; set; }

    public DateTime Queued { get; set; }

    /// <summary>When the server tries it again after the platform did not start the run.</summary>
    public DateTime? NotBefore { get; set; }

    public DateTime? Launched { get; set; }

    public DateTime? Started { get; set; }

    public DateTime? Finished { get; set; }
}

public sealed class StoredBatch
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public required string Owner { get; set; }

    public required string Project { get; set; }

    public DateTime Created { get; set; }
}

/// <summary>A JSON text that belongs to runs, stored once however many of them use it.</summary>
/// <remarks>A column of the type JSON would reorder it. It has a table of its own, because the lists of runs do not need it.</remarks>
public sealed class StoredDocument
{
    public required string Hash { get; set; }

    public required string Content { get; set; }

    public DateTime LastUsed { get; set; }
}

/// <summary>Rows that a run added to one of its tables.</summary>
public sealed class StoredRows
{
    /// <summary>Grows with every entry, so a client can ask for what follows the last one it received.</summary>
    public long Id { get; set; }

    public Guid RunId { get; set; }

    public int Attempt { get; set; }

    public required string Table { get; set; }

    public int FirstRow { get; set; }

    public int Count { get; set; }

    public required string Rows { get; set; }
}

/// <summary>A result that a run replaces, such as its best solution.</summary>
public sealed class StoredValue
{
    public Guid RunId { get; set; }

    public required string Name { get; set; }

    public required string Value { get; set; }
}

public sealed class StoredChange
{
    public long Id { get; set; }

    public Guid RunId { get; set; }

    public DateTime Time { get; set; }

    public int Attempt { get; set; }

    public RunStatus Status { get; set; }

    public string? Message { get; set; }
}

public sealed class StoredImage
{
    public required string Id { get; set; }

    public required string Name { get; set; }

    /// <summary>What the platform needs to start exactly this image.</summary>
    public required string Reference { get; set; }

    public ImageStatus Status { get; set; }

    public string? Message { get; set; }

    /// <summary>The <see cref="WorkerDescription"/> as JSON.</summary>
    public string? Description { get; set; }

    public int Launches { get; set; }

    public string? TokenHash { get; set; }

    public DateTime Created { get; set; }

    public DateTime? Launched { get; set; }
}

/// <summary>Tells the programs of this server apart from those of another one on the same platform.</summary>
public sealed class StoredIdentity
{
    public int Id { get; set; }

    public required string Name { get; set; }

    /// <summary>Changes with the tables, so that a server recognizes those of another version.</summary>
    public required string Tables { get; set; }
}
