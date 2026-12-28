namespace HEAL.HeuristicLib;

/// <summary>A small change to a candidate, described as a value.</summary>
/// <remarks>
/// A move says what changes, such as the segment of a tour to reverse, and <see cref="Apply"/> returns the changed
/// candidate, its neighbor. Applying a move is deterministic: a move that depends on chance or on the search space gets
/// both when it is created or sampled and holds the outcome. Every use of one move on one candidate therefore means the
/// same neighbor, whether the neighbor is built or only scored.
/// <para>
/// Declare a move as a <see langword="readonly"/> <see langword="record"/> <see langword="struct"/>, so that listing
/// moves allocates no objects and equal moves compare equal.
/// </para>
/// </remarks>
public interface IMove<TCandidate>
{
    /// <summary>Returns the neighbor that this move leads to and leaves <paramref name="candidate"/> unchanged.</summary>
    TCandidate Apply(TCandidate candidate);
}
