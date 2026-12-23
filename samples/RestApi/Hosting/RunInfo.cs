using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib.Samples.RestApi;

public enum RunStatus
{
    Queued,
    Running,
    Paused,
    Completed,
    Canceled,
    Failed
}

/// <summary>Everything that determines a run, so the same request reproduces it.</summary>
/// <param name="Problem">The identifier of one of the host's problems.</param>
/// <param name="Configuration">The document of the algorithm.</param>
/// <param name="Seed">The seed of the random source. The host draws one when it is missing.</param>
public sealed record RunRequest(string Problem, ConfigurationDocument Configuration, int? Seed = null);

/// <param name="Id">Identifies the run at this host.</param>
/// <param name="Status">Where the run stands.</param>
/// <param name="Message">Why the run failed, or why the host canceled it.</param>
/// <param name="Problem">The identifier of the problem.</param>
/// <param name="Seed">The seed, also when the host drew it.</param>
/// <param name="Configuration">The document of the algorithm as submitted.</param>
public sealed record RunInfo(Guid Id, RunStatus Status, string? Message, string Problem, int Seed, ConfigurationDocument Configuration);
