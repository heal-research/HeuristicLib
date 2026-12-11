namespace HEAL.HeuristicLib.Execution;

/// <summary>Describes the lifecycle of one prepared and subsequently executed run.</summary>
public enum RunLifecycleState
{
    /// <summary>Setup is complete and execution has not started.</summary>
    Ready,

    /// <summary>An execution entry point has started.</summary>
    Running,

    /// <summary>A pause was requested, or the consumer stopped asking for states and left the stream. The run can continue.</summary>
    Paused,

    /// <summary>The execution stream ended successfully, also when a terminator stopped it.</summary>
    Completed,

    /// <summary>The run's cancellation token was canceled, and the run cannot continue.</summary>
    Canceled,

    /// <summary>Executor construction or execution failed.</summary>
    Failed,

    /// <summary>The consumer ended an experiment's stream early. Unlike a paused run, the experiment cannot continue.</summary>
    Stopped
}
