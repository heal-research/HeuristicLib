using System.Text.Json;
using CommandLine;

namespace HEAL.HeuristicLib.Benchmarks;

public static class Commands
{
    public static int Run(string[] arguments, string folder, CancellationToken stop)
    {
        return Parse(arguments).MapResult(
            (CompareOptions options) => Comparison.Run(options, string.Join(' ', arguments), folder, stop),
            // CommandLineParser ignores surplus positional values on fixed-arity verbs.
            (CatalogOptions _) => arguments.Length == 1 ? WriteJson(Measuring.Names) : 2,
            (MeasureOptions options) => arguments.Length == 2 ? WriteJson(Measuring.Run(options.Workload)) : 2,
            errors => errors.All(error => error is HelpRequestedError or HelpVerbRequestedError or VersionRequestedError) ? 0 : 2);
    }

    public static ParserResult<object> Parse(string[] arguments)
    {
        return Parser.Default.ParseArguments<CompareOptions, CatalogOptions, MeasureOptions>(arguments)
            .WithParsed<CompareOptions>(options => options.Validate());
    }

    private static int WriteJson(object value)
    {
        Console.WriteLine(JsonSerializer.Serialize(value));
        return 0;
    }
}
