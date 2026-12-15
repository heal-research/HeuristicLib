using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators.Terminators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Operators;

/// <summary>Stops an algorithm after the current iteration once a token is canceled.</summary>
/// <remarks>
/// The run completes normally and returns its last state. The token passed to a run cancels the run instead, which
/// throws. A cancellation token exists only in this process, so a configuration holding this terminator cannot be saved.
/// Add the terminator with <c>TerminatedBy</c> right before the run to keep it out of a saved configuration.
/// </remarks>
public sealed record CancellationTokenTerminator<TCandidate>(CancellationToken CancellationToken)
    : StatelessTerminator<TCandidate>
{
    public static Parameter<CancellationTokenTerminator<TCandidate>, CancellationToken> CancellationTokenParameter { get; } =
        new(nameof(CancellationToken), static terminator => terminator.CancellationToken, static (terminator, value) => terminator with { CancellationToken = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [CancellationTokenParameter];

    public override IReadOnlyList<IParameter> GetParameters() => [.. base.GetParameters(), .. Parameters];

    public override bool IsTerminalState() => CancellationToken.IsCancellationRequested;
}

public static class CancellationTokenTerminator
{
    public static CancellationTokenTerminator<TCandidate> For<TCandidate>(IProblem<TCandidate, ISearchSpace<TCandidate>> problem, CancellationToken cancellationToken) => new(cancellationToken);
}
