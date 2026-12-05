namespace HEAL.HeuristicLib.Tests.Docs.Examples.CustomProblem;

#region custom-problem-plan
public sealed record ProductionPlan(
    string[] Products,
    double[] ProfitPerUnit,
    double[] CuttingHoursPerUnit,
    double[] AssemblyHoursPerUnit,
    double CuttingCapacity,
    double AssemblyCapacity,
    int MaximumBatchSize)
{
    public (double Cutting, double Assembly) Usage(IReadOnlyList<int> quantities)
    {
        double cutting = 0, assembly = 0;

        for (var i = 0; i < quantities.Count; i++)
        {
            cutting += quantities[i] * CuttingHoursPerUnit[i];
            assembly += quantities[i] * AssemblyHoursPerUnit[i];
        }

        return (cutting, assembly);
    }

    public double Profit(IReadOnlyList<int> quantities)
    {
        double profit = 0;
        for (var i = 0; i < quantities.Count; i++)
        {
            profit += quantities[i] * ProfitPerUnit[i];
        }

        return profit;
    }

    public bool IsFeasible(IReadOnlyList<int> quantities)
    {
        var (cutting, assembly) = Usage(quantities);
        return cutting <= CuttingCapacity && assembly <= AssemblyCapacity;
    }
}
#endregion custom-problem-plan
