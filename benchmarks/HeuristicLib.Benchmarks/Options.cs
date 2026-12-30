using System.IO.Enumeration;

namespace HEAL.HeuristicLib.Benchmarks;

/// <summary>A mistake in a call, whose message is all the user needs.</summary>
public sealed class UsageException(string message) : Exception(message);

public sealed class Options
{
    /// <param name="arguments">The command, dry or compare, and what follows it.</param>
    public Options(IReadOnlyList<string> arguments)
    {
        Arguments = string.Join(' ', arguments);
        var rest = new Queue<string>(arguments.Skip(1));
        while (rest.TryDequeue(out var argument))
        {
            switch (argument)
            {
                case "--base":
                    Base = Value();
                    break;
                case "--threshold":
                    Threshold = double.TryParse(Value(), out var percent) && percent > 0 && double.IsFinite(percent)
                        ? percent / 100
                        : throw new UsageException("--threshold needs a positive percentage, such as 2.5.");
                    break;
                case "--rounds":
                    Rounds = int.TryParse(Value(), out var rounds) && rounds is >= 4 and <= 20
                        ? rounds
                        : throw new UsageException("--rounds needs an integer from 4 to 20.");
                    break;
                case "--fast-cores":
                    UseFastCores = true;
                    break;
                default:
                    if (argument.StartsWith('-'))
                        throw new UsageException($"{arguments[0]} has no option {argument}.");
                    Patterns.Add(argument);
                    break;
            }

            string Value()
            {
                return rest.TryDequeue(out var value) ? value : throw new UsageException($"{argument} needs a value.");
            }
        }
        if (Base is null)
            throw new UsageException("compare needs --base <revision>.");
    }

    public string Arguments { get; }
    public int Rounds { get; } = 5;
    public string Base { get; }
    public double Threshold { get; } = 0.1;
    public bool UseFastCores { get; }
    public List<string> Patterns { get; } = [];

    /// <summary>The names that match a pattern, or all of them without a pattern.</summary>
    public string[] Select(IReadOnlyList<string> names)
    {
        if (Patterns.Find(pattern => !names.Any(name => Matches(name, pattern))) is string unknown)
            throw new UsageException($"No workload is called '{unknown}'. The command list shows them.");
        return [.. names.Where(name => Patterns.Count == 0 || Patterns.Exists(pattern => Matches(name, pattern)))];
    }

    private static bool Matches(string name, string pattern)
    {
        return FileSystemName.MatchesSimpleExpression(pattern, name, ignoreCase: false);
    }
}
