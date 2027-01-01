using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Stops an algorithm after the current iteration once a token is canceled.</summary>
/// <remarks>
/// The run completes normally and returns its last state. The token passed to a run cancels the run instead, which
/// throws. A cancellation token exists only in this process, so a configuration holding this terminator cannot be saved.
/// Add the terminator with <c>TerminatedBy</c> right before the run to keep it out of a saved configuration.
/// </remarks>
public sealed partial record CancellationTokenTerminator<TCandidate>([property: Parameter] CancellationToken CancellationToken)
    : StatelessTerminator<TCandidate>
{
    public override bool IsTerminalState() => CancellationToken.IsCancellationRequested;
}

public static class CancellationTokenTerminator
{
    public static CancellationTokenTerminator<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, CancellationToken cancellationToken) => new(cancellationToken);
}
