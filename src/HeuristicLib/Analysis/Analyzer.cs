using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>A configuration whose execution node is one run's analysis result.</summary>
/// <remarks>
/// Recording and result lookup use the root scope and span the run, including every turn of a Cycle.
/// <see cref="ResolutionScope.Share"/> does not narrow the result that recording and <c>run.Result(analyzer)</c> use; resolving
/// a shared analyzer directly through a scope gives a separate execution node that nothing records into.
/// Definitions use reference identity and own no run data; synchronization belongs to the result or its recorder.
/// </remarks>
public abstract class Analyzer<TResult> : SubstitutionGroup, IConfigurationNode<TResult> where TResult : class, IRunResult
{
    protected Analyzer() { }

    /// <summary>Creates one run's empty result.</summary>
    /// <param name="scope">The construction scope; use <see cref="ResolutionScope.Results"/> to read other results.</param>
    /// <returns>A fresh result, with no mutable state shared with another run.</returns>
    public abstract TResult CreateExecutionNode(ResolutionScope scope);
}
