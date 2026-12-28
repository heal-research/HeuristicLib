using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>
/// The non-dominated candidates seen so far, kept as one growing set.
/// </summary>
/// <remarks>
/// This is the accumulator behind <see cref="ParetoFrontAnalyzer{T}"/> and <see cref="HyperVolumeSoFar{TCandidate}"/>. It is
/// mutable and belongs to whatever accumulates it. <see cref="Read"/> is safe during the run. <see cref="Points"/> is a live
/// view, so read it once the run has finished.
/// </remarks>
public sealed class ParetoFront<T>(ObjectiveVector referencePoint, ObjectiveDirections objective)
    : IRunResult, IRowSource<EvaluatedCandidate<T>>
{
    private readonly Lock sync = new();
    private readonly List<EvaluatedCandidate<T>> front = [];
    private long version;

    public ObjectiveDirections Objective { get; } = objective;
    public ObjectiveVector ReferencePoint { get; } = referencePoint;

    /// <summary>How many points are on the front.</summary>
    public int Count { get { lock (sync) return front.Count; } }

    /// <summary>The points on the front.</summary>
    public IReadOnlyList<EvaluatedCandidate<T>> Points => front;

    /// <summary>
    /// Copies the points if the front has changed since an earlier read. Any point can disappear, so a reader then receives all
    /// of them.
    /// </summary>
    public RowSlice<EvaluatedCandidate<T>> Read(ResultCursor since)
    {
        lock (sync)
        {
            var keep = since.Version == version && since.Rows <= front.Count ? since.Rows : 0;
            return new(keep, version, [.. front.Skip(keep)]);
        }
    }

    /// <summary>Adds the candidates that are not dominated. Returns whether the front changed.</summary>
    public bool AddPoints(IEnumerable<EvaluatedCandidate<T>> evaluatedCandidates)
    {
        lock (sync)
        {
            var changed = false;
            foreach (var evaluatedCandidate in evaluatedCandidates)
            {
                if (!DominationCalculator.TryAddToParetoFrontInPlace(front, evaluatedCandidate, Objective))
                    continue;
                // Counted for each point, because a later candidate of the batch can throw.
                version++;
                changed = true;
            }
            return changed;
        }
    }

    public void Clear()
    {
        lock (sync)
        {
            front.Clear();
            version++;
        }
    }
}
