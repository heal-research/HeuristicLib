namespace HEAL.HeuristicLib;

/// <summary>What happened to one call of an algorithm's executor.</summary>
public enum AlgorithmCallEvent
{
    /// <summary>The call started: its caller asked for its first state.</summary>
    Started,

    /// <summary>The call yielded all its states and ended.</summary>
    Completed,

    /// <summary>The call ended with an exception other than a cancellation through its token.</summary>
    Failed,

    /// <summary>The call ended before completion: it was canceled, or its caller stopped asking for states.</summary>
    Stopped,
}
