using System.Globalization;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Execution;

/// <summary>What a configuration checks itself against in <see cref="IConfigurationNode.Validate"/>, and where it reports what it finds.</summary>
public sealed class ValidationContext
{
    private readonly IConfigurationNode configuration;
    private readonly List<ValidationDiagnostic> diagnostics;

    // The diagnostics get paths relative to the configuration.
    internal ValidationContext(IConfigurationNode configuration, IProblem? problem, ISearchSpace? searchSpace, List<ValidationDiagnostic> diagnostics)
    {
        this.configuration = configuration;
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
    /// <remarks>
    /// It can be known where <see cref="Problem"/> is not: when a configuration is validated against a search space alone,
    /// and for a child on another problem whose parameter derives the search space with <see cref="IParameter.ChildSearchSpace"/>.
    /// </remarks>
    public ISearchSpace? SearchSpace { get; }

    /// <summary>Reports <paramref name="parameter"/> when the condition does not hold.</summary>
    /// <param name="condition">What the configuration needs in order to run.</param>
    /// <param name="parameter">The declared parameter whose value has to change.</param>
    /// <param name="requirement">
    /// What the value has to fulfill, such as <c>must be positive</c>, written for the person editing the configuration. The
    /// report adds the current value of a number.
    /// </param>
    /// <param name="code">A stable code for a client to act on, <see cref="ValidationCodes.InvalidSetting"/> unless a check supplies its own.</param>
    public void Require(bool condition, IParameter parameter, string requirement, string code = ValidationCodes.InvalidSetting)
    {
        if (condition)
            return;
        var value = parameter.GetValue(configuration) switch
        {
            CountOrFraction number => $", but is {number}",
            IFormattable formattable => $", but is {formattable.ToString(null, CultureInfo.InvariantCulture)}",
            _ => ""
        };
        diagnostics.Add(new(code, ValidationLocation.Empty.Then(parameter.Name), $"{requirement}{value}"));
    }

    /// <summary>Reports the configuration itself when the condition does not hold, for a requirement no single parameter breaks.</summary>
    /// <param name="condition">What the configuration needs in order to run.</param>
    /// <param name="requirement">What the configuration has to fulfill, written for the person editing it. The report names the configuration first.</param>
    /// <param name="code">A stable code for a client to act on, <see cref="ValidationCodes.InvalidConfiguration"/> unless a check supplies its own.</param>
    public void Require(bool condition, string requirement, string code = ValidationCodes.InvalidConfiguration)
    {
        if (!condition)
            diagnostics.Add(new(code, ValidationLocation.Empty, $"{ExecutionSignature.Name(configuration.GetType())} {requirement}"));
    }
}
