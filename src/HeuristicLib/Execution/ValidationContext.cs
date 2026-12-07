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
}

/// <summary>Checks of a configuration against the objective of the problem it runs on.</summary>
/// <remarks>
/// Each check passes while the problem is not known, as <see cref="ValidationContext.Problem"/> describes. The checks
/// report through <see cref="ValidationContext.Require(bool, IParameter, string)"/> and
/// <see cref="ValidationContext.Require(bool, string)"/>, so a check of your own can be written the same way.
/// </remarks>
public static class ObjectiveValidationExtensions
{
    extension(ValidationContext context)
    {
        /// <summary>Reports the configuration when the problem's objective defines no total order, for one that compares any two objective vectors.</summary>
        /// <param name="parameter">The declared parameter whose value makes the configuration compare them, such as a number of elites, or null when it always does.</param>
        public void RequireTotalOrder(IParameter? parameter = null)
        {
            var defined = context.Problem is not IProblem problem || problem.Objective.HasTotalOrder;
            if (parameter is null)
                context.Require(defined, "compares objective vectors by a total order, and the problem's objective defines none");
            else
                context.Require(defined, parameter, "must not require a total order of objective vectors, which the problem's objective does not define");
        }

        /// <summary>Reports the configuration when the problem has more than one objective.</summary>
        public void RequireSingleObjective()
        {
            context.Require(context.Problem is not IProblem problem || problem.Objective.Directions.Length == 1, "needs a single-objective problem");
        }

        /// <summary>Reports <paramref name="parameter"/> when <paramref name="values"/> does not hold one value for each objective of the problem.</summary>
        /// <param name="values">The vector the parameter holds, such as a target to reach.</param>
        /// <param name="parameter">The declared parameter that holds <paramref name="values"/>.</param>
        public void RequireOneValuePerObjective(ObjectiveVector values, IParameter parameter)
        {
            if (context.Problem is IProblem problem)
                context.Require(values.Count == problem.Objective.Directions.Length, parameter,
                    $"must hold one value for each of the {problem.Objective.Directions.Length} objectives, but holds {values.Count}");
        }
    }
}
