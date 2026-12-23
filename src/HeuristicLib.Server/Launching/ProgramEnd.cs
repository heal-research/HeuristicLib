using System.Globalization;

namespace HEAL.HeuristicLib.Server;

/// <summary>Explains to a user how a program ended that sent no outcome.</summary>
public static class ProgramEnd
{
    /// <summary>How many lines of the error output are worth reading.</summary>
    public const int KeptLines = 20;

    private const int KeptCharacters = 2000;

    public static string Describe(int exitCode, string? errors)
    {
        var end = string.Create(CultureInfo.InvariantCulture, $"The program ended with exit code {exitCode} and no result.");
        var text = errors?.Trim() ?? "";
        if (text.Length > KeptCharacters)
            text = text[^KeptCharacters..];
        return $"{end} {text}".TrimEnd();
    }
}
