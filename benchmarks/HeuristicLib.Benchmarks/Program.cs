using System.Text;
using System.Text.Json;
using HEAL.HeuristicLib.Benchmarks;

const string help = """
    dry      [--base <revision>] [workload...]  run every workload once, in both versions if there is a base
    compare  --base <revision> [workload...]    measure the working tree against a revision
    list                                        print the names of the workloads

    A workload is a name from the list, with * as wildcard. Without one, all are used.

    Options of compare
      --threshold <percent>  the change that counts, default 10
      --fast-cores           use only the fast cores, on Windows with a processor that also has slow ones

    Exit code
      0  nothing is slower
      1  at least one workload is slower
      2  wrong options, a workload failed, or the results differ
    """;

Console.OutputEncoding = Encoding.UTF8;

// Ends the measurement in an orderly way, so that the temporary builds are removed.
using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, pressed) =>
{
    pressed.Cancel = true;
    stop.Cancel();
};

try
{
    switch (args.FirstOrDefault())
    {
        case "list":
            foreach (var workload in Catalog.Names)
                Console.WriteLine(workload);
            return 0;
        case "dry" or "compare":
            return Session.Run(new Options(args), ".", stop.Token);
        // Internal: the process that dry and compare start for each measurement.
        case "measure":
            Console.WriteLine(JsonSerializer.Serialize(Measuring.Measure(args[1], dry: args.Length > 2)));
            return 0;
        default:
            Console.WriteLine(help);
            return args.Length == 0 ? 0 : 2;
    }
}
catch (UsageException exception)
{
    await Console.Error.WriteLineAsync(exception.Message);
    return 2;
}
catch (OperationCanceledException)
{
    await Console.Error.WriteLineAsync("Stopped.");
    return 130;
}
