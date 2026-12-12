#region custom-problem-problem-imports
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
#endregion custom-problem-problem-imports

namespace HEAL.HeuristicLib.Tests.Docs.Examples.CustomProblem;

#region custom-problem-problem
public sealed class ProductMixProblem(ProductionPlan plan)
    : SingleSolutionProblem<ProductMixProblem, IntegerVector, IntegerVectorSearchSpace>(
        SingleObjective.Maximize,
        new IntegerVectorSearchSpace(plan.Products.Length, 0, plan.MaximumBatchSize))
{
    public override ObjectiveVector Evaluate(IntegerVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        var quantities = candidate.ToArray();
        var (cutting, assembly) = plan.Usage(quantities);

        var overrun = Math.Max(0.0, cutting - plan.CuttingCapacity)
                    + Math.Max(0.0, assembly - plan.AssemblyCapacity);

        return plan.Profit(quantities) - 100.0 * overrun;
    }
}
#endregion custom-problem-problem
