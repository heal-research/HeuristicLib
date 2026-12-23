namespace HEAL.HeuristicLib.Worker;

/// <summary>What a server tells a program that it starts.</summary>
/// <remarks>
/// A program with both variables in its environment fetches its job from the server and sends its messages there. It opens
/// every connection itself, so the server never has to reach the computer that runs the program.
/// </remarks>
public static class ServerProtocol
{
    /// <summary>The variable with the address of the run or image that the program works for.</summary>
    public const string UrlVariable = "HEURISTICLIB_SERVER_URL";

    /// <summary>The variable with the bearer token that gives access to this one run or image.</summary>
    public const string TokenVariable = "HEURISTICLIB_SERVER_TOKEN";

    /// <summary>How long a program repeats a request that the server does not answer, before it gives up.</summary>
    public static readonly TimeSpan Patience = TimeSpan.FromHours(1);
}

/// <summary>Tells the server that a program starts to work on a run.</summary>
/// <param name="Key">
/// A random text of this program. A program that did not receive the answer sends the same key again and gets the same attempt.
/// </param>
public sealed record AttemptRequest(string Key);

/// <summary>The answer to a program that starts to work on a run.</summary>
/// <param name="Attempt">
/// Counts the programs that started on this run. The server accepts messages of the latest one only, so a program that was
/// given up as lost cannot damage the results.
/// </param>
/// <param name="Job">What to run.</param>
public sealed record AttemptStart(int Attempt, Job Job);

/// <summary>Messages that the server stores together or not at all.</summary>
/// <param name="Sequence">Counts the batches of an attempt from 1, so that the server recognizes a repeated one.</param>
/// <param name="Messages">The messages in the order in which the program produced them.</param>
public sealed record MessageBatch(int Sequence, ValueArray<WorkerMessage> Messages);
