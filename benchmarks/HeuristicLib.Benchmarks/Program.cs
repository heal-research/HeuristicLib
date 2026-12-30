using BenchmarkDotNet.Running;
using HEAL.HeuristicLib.Benchmarks;

if (args.Length == 0 || args[0].StartsWith('-'))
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
    return Commands.Run(args, ".", stop.Token);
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
