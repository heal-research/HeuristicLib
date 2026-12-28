using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Knapsack;

/// <summary>
/// Packs the items with the highest total value whose total weight does not exceed the capacity. The Boolean vector tells
/// for each item whether it is packed.
/// </summary>
/// <remarks>
/// The 0-1 knapsack problem as described by Kellerer, Pferschy and Pisinger (2004), Knapsack Problems, Springer.
/// <para>
/// A selection that is too heavy has the negative excess weight as its objective value. With values that are not negative,
/// every selection that fits is therefore better than every one that does not, and less excess is better than more.
/// </para>
/// <para>
/// Weights are added in floating point. Use whole numbers, such as grams instead of kilograms, when a selection may fill
/// the capacity exactly.
/// </para>
/// </remarks>
public sealed class KnapsackProblem : SingleSolutionProblem<KnapsackProblem, BoolVector, BoolVectorSearchSpace>
{
    /// <exception cref="ArgumentException"><paramref name="weights"/> and <paramref name="values"/> have different lengths.</exception>
    public KnapsackProblem(RealVector weights, RealVector values, double capacity)
        : base(SingleObjective.Maximize, new BoolVectorSearchSpace(weights.Count))
    {
        if (values.Count != weights.Count)
            throw new ArgumentException("Every item needs a weight and a value.", nameof(values));

        Weights = weights;
        Values = values;
        Capacity = capacity;
    }

    /// <summary>The weight of each item. The expected values are not negative.</summary>
    public RealVector Weights { get; }

    /// <summary>The value of each item. The expected values are not negative.</summary>
    public RealVector Values { get; }

    /// <summary>The highest total weight that fits. The expected value is not negative.</summary>
    public double Capacity { get; }

    public override ObjectiveVector Evaluate(
        BoolVector solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        var weight = 0.0;
        var value = 0.0;
        for (var item = 0; item < Weights.Count; item++)
        {
            if (!solution[item])
                continue;
            weight += Weights[item];
            value += Values[item];
        }

        return weight <= Capacity ? value : Capacity - weight;
    }
}
