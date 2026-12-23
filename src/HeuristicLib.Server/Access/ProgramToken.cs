using System.Security.Cryptography;
using System.Text;

namespace HEAL.HeuristicLib.Server;

/// <summary>The token that gives a started program access to its one run or image.</summary>
public static class ProgramToken
{
    private const int Bytes = 32;

    public static string Create() => Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(Bytes));

    /// <summary>What the database stores. A copy of the database does not give access to the runs.</summary>
    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>Reads the token of a request and returns its hash.</summary>
    public static string HashOf(HttpRequest request) => Hash(BearerToken.Read(request) ?? "");
}
