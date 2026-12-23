namespace HEAL.HeuristicLib.Server;

internal static class Program
{
    private static async Task Main(string[] args)
    {
        await using var app = await ServerApp.CreateAsync(args);
        await app.RunAsync();
    }
}
