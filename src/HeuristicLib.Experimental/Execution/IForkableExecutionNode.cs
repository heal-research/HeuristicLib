namespace HEAL.HeuristicLib.Execution;

/// <summary>Opts an executor into independent state copying for an experimental peer scope.</summary>
public interface IForkableExecutionNode : IExecutionNode
{
    /// <summary>Captures state now and returns a factory that creates a fresh copy on every restoration.</summary>
    /// <remarks>
    /// Capture between calls, retain immutable snapshot data, and resolve children through the supplied scope.
    /// Do not capture a live iterator or share mutable state between restorations. The bound problem remains the
    /// same dynamic environment; the factory copies adaptation state, not the environment or run results.
    /// </remarks>
    Func<ResolutionScope, IExecutionNode> Capture();
}

public static class ForkableExecutionNodeExtensions
{
    /// <summary>Copies opted-in local executor state, rebuilding other local executors normally.</summary>
    public static ResolutionScope CreateForkedScope(this ResolutionScope scope) =>
        scope.CreatePeerScope(static node => node is IForkableExecutionNode forkable ? forkable.Capture() : null);
}
