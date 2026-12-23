namespace HEAL.HeuristicLib.Server;

/// <summary>The header with which clients and programs send their tokens.</summary>
public static class BearerToken
{
    private const string Prefix = "Bearer ";

    /// <returns>The token, or null when the request has none.</returns>
    public static string? Read(HttpRequest request)
    {
        var header = request.Headers.Authorization.ToString();
        return header.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase) ? header[Prefix.Length..] : null;
    }
}
