using System.Globalization;
using System.Text.Json;
using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Worker;

namespace HEAL.HeuristicLib.Server;

/// <summary>Checks requests before the server stores them, and fills in what they leave open.</summary>
public sealed class RunRules(ServerOptions options)
{
    // Every request of a batch passes here, and the time to read a configuration grows faster than its length.
    private const int LongestConfiguration = 100_000;
    private const int MostLabels = 50;
    private const int LongestLabel = 200;

    // The smallest share of a core that Docker and Kubernetes enforce well.
    private const double LeastCores = 0.1;

    /// <summary>Checks a request against the description of its image, the rights of the user and the limits.</summary>
    /// <returns>The complete request, or the reason why it is not accepted.</returns>
    /// <remarks>
    /// Only the image can check the settings and the data, because its types are unknown here. A run that it rejects fails.
    /// </remarks>
    public (RunRequest? Request, string? Problem) Complete(RunRequest request, UserInfo user, IReadOnlyList<ImageInfo> approved)
    {
        // The latest image with a name is the first one.
        var image = approved.FirstOrDefault(image => image.Id == request.Image || image.Name == request.Image);
        if (image is null)
            return (null, $"The image '{request.Image}' is not approved.");
        if (image.Description is null)
            return (null, $"The image '{request.Image}' is not ready. {image.Message}".TrimEnd());
        if (image.Description.Problems.FirstOrDefault(offered => offered.Id == request.Problem) is not ProblemDescription problem)
            return (null, $"The image offers no problem '{request.Problem}'.");
        if (request.Data is null && problem.Data is not null)
            return (null, $"The problem '{request.Problem}' requires data.");
        if (request.Data is not null && problem.Data is null)
            return (null, $"The problem '{request.Problem}' takes no data.");

        var (project, refusal) = FindProject(request.Project, user);
        var (resources, excess) = Complete(request.Resources);
        var reason = CheckConfiguration(request.Configuration) ?? CheckLabels(request.Labels) ?? refusal ?? excess;
        return reason is null
            ? (request with { Image = image.Id, Project = project, Resources = resources }, null)
            : (null, reason);
    }

    private static string? CheckConfiguration(JsonElement configuration)
    {
        var text = configuration.GetRawText();
        if (text.Length > LongestConfiguration)
            return $"The configuration has more than {LongestConfiguration} characters.";
        try
        {
            ConfigurationJson.Read(text);
            return null;
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            return $"The configuration is malformed. {exception.Message}";
        }
    }

    private static string? CheckLabels(ValueMap<string, string>? labels)
    {
        if (labels is not ValueMap<string, string> all)
            return null;
        if (all.Count > MostLabels)
            return $"A run can have at most {MostLabels} labels.";
        if (all.Any(label => string.IsNullOrWhiteSpace(label.Key)))
            return "A label needs a name.";
        return all.Any(label => label.Key.Length > LongestLabel || label.Value.Length > LongestLabel)
            ? $"The names and values of labels have at most {LongestLabel} characters."
            : null;
    }

    private static (string? Project, string? Problem) FindProject(string? requested, UserInfo user)
    {
        if (requested is null)
            return user.Projects.IsEmpty ? (null, "You belong to no project, and every run needs one.") : (user.Projects[0], null);
        if (string.IsNullOrWhiteSpace(requested))
            return (null, "The name of the project is empty.");
        return user.IsAdministrator || user.Projects.Contains(requested) ? (requested, null) : (null, $"You are not a member of the project '{requested}'.");
    }

    private (RunResources Resources, string? Problem) Complete(RunResources? requested)
    {
        var (preset, maximum) = (options.Limits.Default, options.Limits.Maximum);
        var resources = new RunResources(
            requested?.Cores ?? preset.Cores,
            requested?.MemoryMegabytes ?? preset.MemoryMegabytes,
            requested?.MaximumSeconds ?? preset.MaximumSeconds);
        var problem = resources switch
        {
            { Cores: not >= LeastCores } => string.Create(CultureInfo.InvariantCulture, $"A run needs at least {LeastCores} cores."),
            { MemoryMegabytes: not > 0 } or { MaximumSeconds: not > 0 } => "The memory and the time of a run must be positive.",
            _ when resources.Cores > maximum.Cores => string.Create(CultureInfo.InvariantCulture, $"A run can use at most {maximum.Cores} cores."),
            _ when resources.MemoryMegabytes > maximum.MemoryMegabytes => $"A run can use at most {maximum.MemoryMegabytes} MB of memory.",
            _ when resources.MaximumSeconds > maximum.MaximumSeconds => string.Create(CultureInfo.InvariantCulture, $"A run can take at most {maximum.MaximumSeconds} seconds."),
            _ => null
        };
        return (resources, problem);
    }
}
