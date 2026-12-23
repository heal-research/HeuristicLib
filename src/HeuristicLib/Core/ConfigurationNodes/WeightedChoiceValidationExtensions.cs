using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>Checks of a configuration that chooses among its children by weight.</summary>
/// <remarks>
/// <c>ChoosePerInvocationOperator</c> and <c>ChoosePerItemOperator</c> check their children and weights with it, and a
/// weighted choice of your own can do the same.
/// </remarks>
public static class WeightedChoiceValidationExtensions
{
    extension(ValidationContext context)
    {
        /// <summary>
        /// Reports <paramref name="childrenParameter"/> when there are no children to choose from, and
        /// <paramref name="weightsParameter"/> when the weights are neither empty, which chooses every child uniformly, nor
        /// one for each child.
        /// </summary>
        /// <param name="children">The children to choose among.</param>
        /// <param name="childrenParameter">The declared parameter that holds <paramref name="children"/>.</param>
        /// <param name="weights">The relative weight of each child, in child order.</param>
        /// <param name="weightsParameter">The declared parameter that holds <paramref name="weights"/>.</param>
        public void RequireWeightedChoice<TChild>(ValueArray<TChild> children, IParameter childrenParameter,
            ValueArray<double> weights, IParameter weightsParameter)
        {
            context.Require(children.Count > 0, childrenParameter, "must not be empty");
            context.Require(weights.Count == 0 || weights.Count == children.Count, weightsParameter,
                $"must be empty or hold one weight for each of the {children.Count} children, but holds {weights.Count}");
        }
    }
}
