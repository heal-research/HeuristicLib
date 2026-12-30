using System.Text.Json;
using BenchmarkDotNet.Running;
using HEAL.HeuristicLib.Benchmarks;

if (args is ["catalog"])
{
    Console.WriteLine(JsonSerializer.Serialize(Measuring.Names));
    return 0;
}

if (args is ["measure", var workload])
{
    Console.WriteLine(JsonSerializer.Serialize(Measuring.Run(workload)));
    return 0;
}

if (args is not ["compare", ..])
{
    var summaries = BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args).ToArray();
    var failed = summaries.Any(summary => summary.HasCriticalValidationErrors || summary.Reports.Any(report => !report.Success));
    return failed || (summaries.Length == 0 && args.Contains("--job")) ? 2 : 0;
}

using var stop = new CancellationTokenSource();
Console.CancelKeyPress += (_, pressed) =>
{
    pressed.Cancel = true;
    stop.Cancel();
};

try
{
    return Comparison.Run(new Options(args), ".", stop.Token);
}
catch (UsageException exception)
{
    await Console.Error.WriteLineAsync(exception.Message);
    return 2;
}
catch (OperationCanceledException)
{
    return 130;
}
