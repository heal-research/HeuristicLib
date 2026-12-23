using System.Text.Json;
using System.Text.Json.Serialization;
using HEAL.HeuristicLib.Configuration;

namespace HEAL.HeuristicLib.Worker;

/// <summary>What a program can run. The <c>describe</c> command writes it.</summary>
/// <param name="Version">The version of the formats in this file. A server rejects a version that it does not know.</param>
/// <param name="Problems">The problems that the program offers.</param>
/// <param name="Components">The descriptions of all catalog entries.</param>
public sealed record WorkerDescription(int Version, ValueArray<ProblemDescription> Problems, ValueArray<JsonElement> Components)
{
    public const int CurrentVersion = 1;
}

/// <param name="Id">Identifies the problem within the program.</param>
/// <param name="Candidate">The name of the candidate type.</param>
/// <param name="Objectives">The direction in which each objective improves.</param>
/// <param name="Tables">The tables that every run on this problem records.</param>
/// <param name="ConfigurationSchema">The JSON Schema of the configurations that can solve the problem.</param>
/// <param name="Data">The data that a job has to supply, or null for a problem that brings its own.</param>
public sealed record ProblemDescription(
    string Id,
    string Candidate,
    ValueArray<ObjectiveDirection> Objectives,
    ValueArray<TableDescription> Tables,
    JsonElement ConfigurationSchema,
    DataDescription? Data = null);

/// <param name="Schema">The JSON Schema of the data.</param>
/// <param name="Example">Data that the problem accepts.</param>
public sealed record DataDescription(JsonElement Schema, JsonElement Example);

/// <summary>Everything that determines a run. The <c>run</c> command reads it.</summary>
/// <param name="Problem">The identifier of a problem that the program offers.</param>
/// <param name="Configuration">The document of the algorithm.</param>
/// <param name="Seed">The seed of the random source.</param>
/// <param name="Data">The data of the problem, for a problem that requires it.</param>
/// <param name="MaximumSeconds">When the program gives up, so that it also ends if nobody waits for it any more.</param>
public sealed record Job(string Problem, ConfigurationDocument Configuration, int Seed, JsonElement? Data = null, double? MaximumSeconds = null);

/// <summary>One line that the <c>run</c> command writes. The <c>event</c> field tells the kinds apart.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "event")]
[JsonDerivedType(typeof(RowsMessage), "rows")]
[JsonDerivedType(typeof(ValueMessage), "value")]
[JsonDerivedType(typeof(EndMessage), "end")]
public abstract record WorkerMessage;

/// <summary>Appends rows to a table.</summary>
public sealed record RowsMessage(string Result, ValueArray<ValueArray<object>> Rows) : WorkerMessage;

/// <summary>Replaces the value of the same name.</summary>
public sealed record ValueMessage(ResultValue Value) : WorkerMessage;

/// <summary>The last line of a run.</summary>
/// <param name="Outcome">How the run ended.</param>
/// <param name="Message">Why it did not complete.</param>
/// <param name="Report">The report on a rejected configuration.</param>
public sealed record EndMessage(JobOutcome Outcome, string? Message = null, JsonElement? Report = null) : WorkerMessage;

public enum JobOutcome
{
    Completed,
    Rejected,
    Canceled,
    Failed
}
