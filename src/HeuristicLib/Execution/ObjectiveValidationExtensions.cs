using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Execution;

/// <summary>Checks of a configuration against the objective of the problem it runs on.</summary>
/// <remarks>
/// Each check passes while the problem is not known, as <see cref="ValidationContext.Problem"/> describes. The checks
/// report through <see cref="ValidationContext.Require(bool, IParameter, string, string)"/> and
/// <see cref="ValidationContext.Require(bool, string, string)"/>, so a check of your own can be written the same way.
/// </remarks>
public static class ObjectiveValidationExtensions
{
    private const string TotalOrderAdvice = "an objective with one, such as MultiObjective.WeightedSum, or an algorithm that works without one, such as NSGA2";

    extension(ValidationContext context)
    {
        /// <summary>Reports the configuration when the problem's objective defines no total order, for one that compares any two objective vectors.</summary>
        /// <param name="parameter">The declared parameter whose value makes the configuration compare them, such as a number of elites, or null when it always does.</param>
        public void RequireTotalOrder(IParameter? parameter = null)
        {
            var defined = context.Problem is not IProblem problem || problem.Objective.HasTotalOrder;
            if (parameter is null)
                context.Require(defined, $"compares objective vectors by a total order, which the problem's objective does not define. Use {TotalOrderAdvice}");
            else
                context.Require(defined, parameter, $"must not require a total order of objective vectors, which the problem's objective does not define (use {TotalOrderAdvice})");
        }

        /// <summary>Reports the configuration when the problem has more than one objective.</summary>
        public void RequireSingleObjective()
        {
            context.Require(context.Problem is not IProblem problem || problem.Objective.Directions.Length == 1,
                "needs a single-objective problem. Use an algorithm for several objectives, such as NSGA2, or a problem that returns their weighted sum as its only objective value");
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
