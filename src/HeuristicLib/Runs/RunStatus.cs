namespace HEAL.HeuristicLib;

/// <summary>Where the run of a <see cref="RunSession"/> stands, read at one moment.</summary>
/// <param name="State">
/// The state of the run as the session shows it. The final states appear once nothing of the run executes any more.
/// </param>
/// <param name="PauseRequested">Whether the run is still finishing the iteration after which it pauses.</param>
/// <param name="CancelRequested">
/// Whether <see cref="RunSession.Cancel"/> was called, also after the end. The run is <see cref="RunLifecycleState.Running"/>
/// until its operators have reacted.
/// </param>
/// <param name="Failure">The exception that ended the run as <see cref="RunLifecycleState.Failed"/>, or null in every other state.</param>
public readonly record struct RunStatus(
    RunLifecycleState State, bool PauseRequested = false, bool CancelRequested = false, Exception? Failure = null)
{
    /// <summary>Whether the run is completed, canceled or failed, and so cannot continue.</summary>
    public bool HasEnded => State is RunLifecycleState.Completed or RunLifecycleState.Canceled or RunLifecycleState.Failed;
}
