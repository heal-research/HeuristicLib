namespace HEAL.HeuristicLib.Analysis;

/// <summary>What a trace does with one computed value.</summary>
public enum RetentionDecision
{
    /// <summary>Store the value as a new entry. This is the value an unset decision has.</summary>
    Append,

    /// <summary>Replace the latest entry, or append the first entry when none exists.</summary>
    ReplaceLatest,

    /// <summary>Drop the value. The entries already stored are untouched.</summary>
    Skip
}
