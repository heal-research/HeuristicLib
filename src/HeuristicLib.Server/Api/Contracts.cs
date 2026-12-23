using System.Text.Json;
using System.Text.Json.Serialization;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Worker;

namespace HEAL.HeuristicLib.Server;

public enum RunStatus
{
    /// <summary>No program works on the run yet, or the last one was lost.</summary>
    Queued,
    Running,
    Completed,
    Canceled,
    Failed
}

/// <summary>Runs of a higher priority start first within their project.</summary>
public enum RunPriority
{
    Low,
    Normal,
    High
}

/// <param name="Cores">The processor cores, also as a fraction of at least 0.1.</param>
/// <param name="MemoryMegabytes">The memory. A run that needs more fails.</param>
/// <param name="MaximumSeconds">How long the run can execute, without the time it waits.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RunResources(double? Cores = null, int? MemoryMegabytes = null, double? MaximumSeconds = null);

/// <summary>Everything that determines a run, so the same request reproduces it.</summary>
/// <param name="Problem">The identifier of a problem that the image offers.</param>
/// <param name="Configuration">
/// The <see cref="ConfigurationDocument"/> of the algorithm. The description of the image has the JSON Schema for each of its problems.
/// </param>
/// <param name="Image">The identifier or the name of an approved image.</param>
/// <param name="Seed">The seed of the random source. The server draws one when it is missing.</param>
/// <param name="Data">The data of the problem, for a problem that requires it.</param>
/// <param name="Labels">Names and values that tell the runs of a batch apart, such as the settings that a grid varies.</param>
/// <param name="Resources">What the run needs, or null for the defaults of the server.</param>
/// <param name="Project">The project that the run belongs to, or null for the first one of the user.</param>
/// <param name="Priority">When the run starts compared with others of its project.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RunRequest(
    string Problem,
    JsonElement Configuration,
    string Image,
    int? Seed = null,
    JsonElement? Data = null,
    ValueMap<string, string>? Labels = null,
    RunResources? Resources = null,
    string? Project = null,
    RunPriority Priority = RunPriority.Normal);

/// <param name="Id">Identifies the run at this server.</param>
/// <param name="Status">Where the run stands.</param>
/// <param name="Message">Why the run waits, failed or was canceled.</param>
/// <param name="Problem">The identifier of the problem.</param>
/// <param name="Seed">The seed, also when the server drew it.</param>
/// <param name="Image">The identifier of the image that executes the run.</param>
/// <param name="Owner">Who submitted the run.</param>
/// <param name="Project">The project that the run belongs to.</param>
/// <param name="Priority">When the run starts compared with others of its project.</param>
/// <param name="Resources">What the run can use.</param>
/// <param name="Attempt">How many programs have started on the run.</param>
/// <param name="Created">When the client submitted the run.</param>
/// <param name="Queued">When the run began to wait, which is later than <paramref name="Created"/> after a restart.</param>
/// <param name="Started">When the latest program started, unless the run waits again.</param>
/// <param name="Finished">When the run reached its final status.</param>
/// <param name="Quality">The quality of the best solution so far.</param>
/// <param name="Batch">The batch that the run belongs to.</param>
/// <param name="Labels">The labels as submitted.</param>
/// <param name="Configuration">The document of the algorithm as submitted. Only the request for this one run returns it.</param>
/// <param name="Data">The data of the problem as submitted. Only the request for this one run returns it.</param>
/// <param name="Report">The report on a configuration that the image rejected. Only the request for this one run returns it.</param>
public sealed record RunInfo(
    Guid Id,
    RunStatus Status,
    string? Message,
    string Problem,
    int Seed,
    string Image,
    string Owner,
    string Project,
    RunPriority Priority,
    RunResources Resources,
    int Attempt,
    DateTime Created,
    DateTime Queued,
    DateTime? Started,
    DateTime? Finished,
    JsonElement? Quality,
    Guid? Batch,
    JsonElement? Labels,
    JsonElement? Configuration = null,
    JsonElement? Data = null,
    JsonElement? Report = null);

/// <summary>One change of a run.</summary>
/// <param name="Time">When it happened.</param>
/// <param name="Attempt">The attempt that it belongs to.</param>
/// <param name="Status">The status after the change.</param>
/// <param name="Message">What happened.</param>
public sealed record RunChange(DateTime Time, int Attempt, RunStatus Status, string? Message);

/// <param name="Name">What the batch is about.</param>
/// <param name="Runs">The runs. The server stores all of them or none.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BatchRequest(string Name, ValueArray<RunRequest> Runs);

/// <param name="Id">Identifies the batch at this server.</param>
/// <param name="Name">What the batch is about.</param>
/// <param name="Owner">Who submitted the batch.</param>
/// <param name="Project">The project that its runs belong to.</param>
/// <param name="Created">When the client submitted the batch.</param>
/// <param name="Runs">How many runs have each status.</param>
public sealed record BatchInfo(Guid Id, string Name, string Owner, string Project, DateTime Created, RunCounts Runs);

public sealed record RunCounts(int Queued, int Running, int Completed, int Canceled, int Failed);

public enum ImageStatus
{
    /// <summary>The server asks the image what it can run.</summary>
    Checking,

    /// <summary>Clients can submit runs.</summary>
    Ready,

    /// <summary>The image did not describe itself.</summary>
    Failed,

    /// <summary>An administrator withdrew the approval. The results of its runs stay readable.</summary>
    Withdrawn
}

/// <param name="Name">The name of the image, such as <c>ghcr.io/heal-research/shift-planning:1.0</c>.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ImageRequest(string Name);

/// <param name="Id">Identifies the exact content of the image.</param>
/// <param name="Name">The name under which it was approved.</param>
/// <param name="Status">Whether clients can submit runs.</param>
/// <param name="Problems">The identifiers of the problems that it offers.</param>
/// <param name="Message">What the server waits for, or why the image failed.</param>
public sealed record ImageSummary(string Id, string Name, ImageStatus Status, ValueArray<string> Problems, string? Message);

/// <param name="Id">Identifies the exact content of the image.</param>
/// <param name="Name">The name under which it was approved.</param>
/// <param name="Status">Whether clients can submit runs.</param>
/// <param name="Message">What the server waits for, or why the image failed.</param>
/// <param name="Description">What the image can run, once the server knows it.</param>
public sealed record ImageInfo(string Id, string Name, ImageStatus Status, string? Message, WorkerDescription? Description);

/// <summary>How clients prove who they are.</summary>
/// <param name="Mode">What the server accepts.</param>
/// <param name="HasSignIn">Whether <c>/sign-in</c> leads a browser to the provider.</param>
/// <param name="Authority">The address of the OpenID Connect provider.</param>
/// <param name="DeviceClientId">The client with which a script signs in at the provider, through the device authorization grant.</param>
public sealed record AccessInfo(AccessMode Mode, bool HasSignIn, string? Authority, string? DeviceClientId);

/// <summary>Who the server takes a client for.</summary>
/// <param name="Name">The name of the user.</param>
/// <param name="Projects">The projects of the user. Runs without a project belong to the first one.</param>
/// <param name="IsAdministrator">Whether the user approves images and manages the runs of everyone.</param>
public sealed record UserInfo(string Name, ValueArray<string> Projects, bool IsAdministrator);
