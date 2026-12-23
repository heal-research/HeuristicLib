using System.Globalization;

namespace HEAL.HeuristicLib.Samples.RestApi;

public static class Program
{
    /// <summary>Starts the server. The only argument is the port: <c>dotnet run --project samples/RestApi -- 5081</c>.</summary>
    public static async Task Main(string[] args)
    {
        var port = args.Length > 0 ? int.Parse(args[0], CultureInfo.InvariantCulture) : 5080;
        await SearchApi.Create(port, new RunLimits()).RunAsync();
    }
}
