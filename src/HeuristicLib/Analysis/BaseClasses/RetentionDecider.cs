namespace HEAL.HeuristicLib.Analysis;

/// <summary>The decisions of one trace, with the progress its retention keeps, such as a count or the previous value.</summary>
/// <remarks>The trace calls its decider under its own lock, one value at a time.</remarks>
public abstract class RetentionDecider<TValue>
{
    /// <summary>Decides how to retain the value, updating this result's retention progress.</summary>
    /// <remarks>Must return a defined <see cref="RetentionDecision"/>; an unknown value fails collection.</remarks>
    public abstract RetentionDecision Decide(TValue value);
}
