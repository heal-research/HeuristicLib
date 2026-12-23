using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Channels;

namespace HEAL.HeuristicLib.Worker;

/// <summary>Fetches the job of this program from a server and sends the messages of the run there.</summary>
/// <remarks>
/// The run continues while the server is unreachable, for example during an update. The messages wait here meanwhile.
/// </remarks>
internal sealed class ServerConnection(Uri address, string token) : IDisposable
{
    private static readonly TimeSpan SendInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan FirstRetry = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan LongestRetry = TimeSpan.FromSeconds(15);

    private readonly HttpClient client = new() { DefaultRequestHeaders = { Authorization = new AuthenticationHeaderValue("Bearer", token) } };
    private readonly Channel<IReadOnlyList<WorkerMessage>> messages = Channel.CreateUnbounded<IReadOnlyList<WorkerMessage>>();
    private readonly TaskCompletionSource finishing = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task<bool> sending = Task.FromResult(true);

    /// <summary>Connects to the server that started this program.</summary>
    /// <returns>Null when no server did.</returns>
    public static ServerConnection? FromEnvironment()
    {
        return Environment.GetEnvironmentVariable(ServerProtocol.UrlVariable) is string url
               && Environment.GetEnvironmentVariable(ServerProtocol.TokenVariable) is string token
            // The paths of the requests continue the address, which requires the slash.
            ? new ServerConnection(new Uri($"{url.TrimEnd('/')}/"), token)
            : null;
    }

    public async Task DescribeAsync(WorkerDescription description)
    {
        using var response = await SendAsync(HttpMethod.Put, "description", description);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Fetches the job and starts to send messages.</summary>
    /// <returns>Null when the server does not need the run any more.</returns>
    public async Task<Job?> BeginAsync()
    {
        using var response = await SendAsync(HttpMethod.Post, "attempts", new AttemptRequest(Guid.NewGuid().ToString("N")));
        if (IsWithdrawn(response))
            return null;
        response.EnsureSuccessStatusCode();
        var start = await response.Content.ReadFromJsonAsync<AttemptStart>(WorkerJson.Options);
        sending = SendMessagesAsync(start!.Attempt);
        return start.Job;
    }

    /// <summary>Queues messages without waiting for the server, which stores them together.</summary>
    public void Send(IReadOnlyList<WorkerMessage> together) => messages.Writer.TryWrite(together);

    /// <summary>Ends early when the server withdraws the run, because it was canceled or because another program took it over.</summary>
    /// <returns>False when the server withdrew the run.</returns>
    public Task<bool> Sending => sending;

    /// <summary>Waits until the server has every message.</summary>
    /// <returns>False when the server withdrew the run.</returns>
    public Task<bool> FinishAsync()
    {
        messages.Writer.Complete();
        finishing.SetResult();
        return sending;
    }

    public void Dispose() => client.Dispose();

    private async Task<bool> SendMessagesAsync(int attempt)
    {
        var sequence = 0;
        while (await messages.Reader.WaitToReadAsync())
        {
            var waiting = new List<WorkerMessage>();
            while (messages.Reader.TryRead(out var together))
                waiting.AddRange(together);

            using var response = await SendAsync(HttpMethod.Post, $"attempts/{attempt}/messages", new MessageBatch(++sequence, Combine(waiting)));
            if (IsWithdrawn(response))
                return false;
            response.EnsureSuccessStatusCode();
            // Collects the messages of an interval, so a fast run does not send thousands of small requests.
            await Task.WhenAny(Task.Delay(SendInterval), finishing.Task);
        }
        return true;
    }

    // One message per table with all its rows, the latest of each value, and the end last.
    private static ValueArray<WorkerMessage> Combine(List<WorkerMessage> messages)
    {
        var rows = messages.OfType<RowsMessage>().GroupBy(message => message.Result)
            .Select(table => new RowsMessage(table.Key, [.. table.SelectMany(message => message.Rows)]));
        var values = messages.OfType<ValueMessage>().GroupBy(message => message.Value.Name).Select(value => value.Last());
        return [.. rows, .. values, .. messages.OfType<EndMessage>()];
    }

    private static bool IsWithdrawn(HttpResponseMessage response) => response.StatusCode == HttpStatusCode.Gone;

    // Repeats a request until the server answers it. A repeated batch keeps its number, so it is not stored twice.
    private async Task<HttpResponseMessage> SendAsync<TContent>(HttpMethod method, string path, TContent content)
    {
        var started = Stopwatch.StartNew();
        var delay = FirstRetry;
        while (true)
        {
            try
            {
                using var request = new HttpRequestMessage(method, new Uri(address, path));
                request.Content = JsonContent.Create(content, options: WorkerJson.Options);
                var response = await client.SendAsync(request);
                if (!IsTemporary(response.StatusCode))
                    return response;
                response.Dispose();
                await Console.Error.WriteLineAsync($"The server answered {(int)response.StatusCode}. Trying again.");
            }
            catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
            {
                await Console.Error.WriteLineAsync($"The server is unreachable: {exception.Message} Trying again.");
            }

            if (started.Elapsed > ServerProtocol.Patience)
                throw new HttpRequestException($"The server was unreachable for {ServerProtocol.Patience.TotalMinutes} minutes.");
            // Programs that lost the server together do not return together.
            await Task.Delay(delay * (0.5 + (System.Random.Shared.NextDouble() / 2)));
            delay = delay * 2 < LongestRetry ? delay * 2 : LongestRetry;
        }
    }

    // The server itself never answers that a program has no access or that a run does not exist. A proxy does so without the server.
    private static bool IsTemporary(HttpStatusCode status)
    {
        return status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound
                   or HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests
               || (int)status >= 500;
    }
}
