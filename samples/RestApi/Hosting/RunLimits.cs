namespace HEAL.HeuristicLib.Samples.RestApi;

/// <summary>What the host allows, whatever a client requests.</summary>
public sealed record RunLimits
{
    /// <summary>How many runs execute at once. Further runs wait in the queue.</summary>
    public int ParallelRuns { get; init; } = Math.Max(1, Environment.ProcessorCount / 2);

    /// <summary>How many runs the host keeps in memory. A new run replaces the oldest finished one.</summary>
    public int StoredRuns { get; init; } = 100;

    /// <summary>How long one run can execute, without the time it waits or is paused.</summary>
    public TimeSpan ExecutionTime { get; init; } = TimeSpan.FromMinutes(5);
}
