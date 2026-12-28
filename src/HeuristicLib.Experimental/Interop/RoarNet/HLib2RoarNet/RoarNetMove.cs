namespace HEAL.HeuristicLib.Interop.RoarNet;

public interface IRoarNetMove<TG> : Move
{
    IRoarNetSolution<TG> Apply(IRoarNetSolution<TG> solution);
    double? LowerBoundIncrement(IRoarNetSolution<TG> solution);
    double? ObjectiveValueIncrement(IRoarNetSolution<TG> solution);
    IRoarNetSolution<TG> Revert(IRoarNetSolution<TG> solution);
}

/// <param name="neighbor">The batch with only the neighbor that the move leads to.</param>
/// <param name="neighborhood">The neighborhood that created the move.</param>
public readonly struct RoarNetMove<TG, TS, TP>(Neighbors<TG> neighbor, RoarNetNeighborhood<TG, TS, TP> neighborhood) : IRoarNetMove<TG>
    where TS : class, ISearchSpace<TG>
    where TP : class, IProblem<TG, TS>
{
    private readonly IMove<TG> move = neighbor.GetMove(0);

    public IRoarNetSolution<TG> Apply(IRoarNetSolution<TG> solution) => neighborhood.ApplyMove(move, solution);
    public double? LowerBoundIncrement(IRoarNetSolution<TG> solution) => throw new NotSupportedException();

    // A neighbor is scored for the solution it was created for. For another one only a full evaluation tells.
    public double? ObjectiveValueIncrement(IRoarNetSolution<TG> solution)
    {
        if (solution.ObjectiveValue is not double objectiveValue)
            return null;

        var score = EqualityComparer<TG>.Default.Equals(neighbor.Current, solution.Genotype)
            ? neighborhood.TryScore(neighbor, objectiveValue)
            : null;
        return (score ?? Apply(solution).ObjectiveValue) - objectiveValue;
    }

    public IRoarNetSolution<TG> Revert(IRoarNetSolution<TG> solution) => throw new NotSupportedException();
}
