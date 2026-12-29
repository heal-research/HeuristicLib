using System.Security.Cryptography;
using System.Text;
using HEAL.HeuristicLib.Benchmarks.Workloads;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>How the results of all processes of a workload relate. Only the first two allow a statement about speed.</summary>
public enum Agreement
{
    Same,

    /// <summary>Equal to nine significant digits, as after summing in another order.</summary>
    Rounding,

    Different
}

/// <summary>What a workload computed. Two versions did the same work only if their digests agree.</summary>
/// <param name="Exact">A hash of every value, bit by bit.</param>
/// <param name="Rounded">The same with every floating-point number rounded to nine significant digits.</param>
public sealed record ResultDigest(string Exact, string Rounded)
{
    public static ResultDigest Of(object? result)
    {
        var hasher = new ResultHasher();
        hasher.Add(result);
        return hasher.Digest();
    }

    public static Agreement Compare(IEnumerable<ResultDigest> digests)
    {
        ResultDigest[] different = [.. digests.Distinct()];
        if (different.Length <= 1)
            return Agreement.Same;
        return different.DistinctBy(digest => digest.Rounded).Count() == 1 ? Agreement.Rounding : Agreement.Different;
    }
}

/// <summary>
/// Writes values one after the other. Each has a letter for its kind, so 1 and 1.0 differ, and an end, so values cannot
/// merge.
/// </summary>
public sealed class ResultHasher
{
    private readonly StringBuilder exact = new();
    private readonly StringBuilder rounded = new();

    public void Add(double value)
    {
        // Every NaN counts as the same result.
        exact.Append($"d{BitConverter.DoubleToInt64Bits(double.IsNaN(value) ? double.NaN : value)};");
        // Adding zero turns -0 into 0.
        rounded.Append($"d{value + 0.0:E8};");
    }

    public void Add(long value)
    {
        Append($"i{value};");
    }

    public void Add(string value)
    {
        Append($"s{value.Length}:{value};");
    }

    public void AddNull()
    {
        Append("n;");
    }

    /// <summary>Marks the start of a list, so that [1], [2, 3] and [1, 2], [3] differ.</summary>
    public void Begin(int count)
    {
        Append($"l{count};");
    }

    public ResultDigest Digest()
    {
        return new ResultDigest(Hash(exact), Hash(rounded));
    }

    private void Append(string text)
    {
        exact.Append(text);
        rounded.Append(text);
    }

    private static string Hash(StringBuilder text)
    {
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..16];
    }
}
