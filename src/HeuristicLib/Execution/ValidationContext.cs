using System.Globalization;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Execution;

/// <summary>What a configuration checks itself against in <see cref="IConfigurationNode.Validate"/>, and where it reports what it finds.</summary>
public sealed class ValidationContext
{
    private readonly IConfigurationNode configuration;
    private readonly string path;
    private readonly List<ValidationDiagnostic> diagnostics;

    internal ValidationContext(IConfigurationNode configuration, string path, IProblem? problem, ISearchSpace? searchSpace, List<ValidationDiagnostic> diagnostics)
    {
        this.configuration = configuration;
        this.path = path;
        this.diagnostics = diagnostics;
        Problem = problem;
        SearchSpace = searchSpace;
    }

    /// <summary>The problem the configuration runs on, or null when it is not known yet.</summary>
    /// <remarks>
    /// It is not known when a configuration is validated without a problem, for a child that runs on another problem
    /// than the one being validated, and for a role whose execution node is built without a problem. Skip the checks that
    /// need it then. Operators and algorithms are checked again when they are built, where it is known.
    /// </remarks>
    public IProblem? Problem { get; }

    /// <summary>The search space the configuration runs over, or null when it is not known yet.</summary>
    /// <remarks>It is null where <see cref="Problem"/> is, except when a configuration is validated against a search space alone.</remarks>
    public ISearchSpace? SearchSpace { get; }

    /// <summary>Reports <paramref name="parameter"/> when the condition does not hold.</summary>
    /// <param name="condition">What the configuration needs in order to run.</param>
    /// <param name="parameter">The declared parameter whose value has to change.</param>
    /// <param name="requirement">What the value has to fulfill, such as <c>must be positive</c>. The report adds the current value of a number.</param>
    public void Require(bool condition, IParameter parameter, string requirement)
    {
        if (condition)
            return;
        var value = parameter.GetValue(configuration) is IFormattable formattable
            ? $", but is {formattable.ToString(null, CultureInfo.InvariantCulture)}"
            : "";
        diagnostics.Add(new(ParameterPathResolution.Combine(path, parameter.Name), $"{requirement}{value}"));
    }

    /// <summary>Reports the configuration itself when the condition does not hold, for a requirement no single parameter breaks.</summary>
    public void Require(bool condition, string requirement)
    {
        if (!condition)
            diagnostics.Add(new(path, $"{ExecutionSignature.Name(configuration.GetType())} {requirement}"));
    }

    /// <summary>Reports the configuration when the problem's objective defines no total order, for one that compares any two objective vectors.</summary>
    /// <param name="parameter">The declared parameter whose value makes the configuration compare them, such as a number of elites, or null when it always does.</param>
    public void RequireTotalOrder(IParameter? parameter = null)
    {
        if (Problem?.Objective.TotalOrderComparer is not NoTotalOrderComparer)
            return;
        var name = ExecutionSignature.Name(configuration.GetType());
        diagnostics.Add(parameter is null
            ? new(path, $"{name} compares objective vectors by a total order, and the problem's objective defines none")
            : new(ParameterPathResolution.Combine(path, parameter.Name), string.Create(CultureInfo.InvariantCulture,
                $"the value {parameter.GetValue(configuration)} makes {name} compare objective vectors by a total order, and the problem's objective defines none")));
    }
}
