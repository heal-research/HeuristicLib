using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Interop.RoarNet;

public interface IRoarNetProblem<TG> : Problem
{
    IRoarNetNeighborhood<TG> ConstructionNeighbourhood();
    IRoarNetNeighborhood<TG> DestructionNeighbourhood();
    IRoarNetNeighborhood<TG> LocalNeighbourhood();

    IRoarNetSolution<TG> EmptySolution();
    IRoarNetSolution<TG> RandomSolution();
    IRoarNetSolution<TG>? HeuristicSolution();
    double? LowerBound(TG genotype);
    double? Objective(TG genotype);
}

public interface IRoarNetOperationsProblem<TG, out TS, out TP> : IRoarNetProblem<TG>
    where TS : class, ISearchSpace<TG>
    where TP : class, IProblem<TG, TS>
{
    TP Problem { get; }
    TS SearchSpace { get; }

    /// <summary>Returns the objective value of the only neighbor of the batch, or null when it has to be built and evaluated.</summary>
    /// <param name="neighbor">The batch with one neighbor.</param>
    /// <param name="objectiveValue">The objective value of the solution the neighbor belongs to.</param>
    double? TryScore(Neighbors<TG> neighbor, double objectiveValue);
}

public record RoarNetProblem<TG, TS, TP>(
    TP Problem,
    IEvaluationExecutor<TG> Evaluator,
    IEvaluationExecutor<TG> BoundsEvaluator,
    RoarNetMoveOperators<TG> ConstructionNeighborhood,
    RoarNetMoveOperators<TG> DestructionNeighborhood,
    RoarNetMoveOperators<TG> LocalNeighborhood,
    ICreationExecutor<TG> EmptyCreator,
    ICreationExecutor<TG> RandomCreator,
    ICreationExecutor<TG> HeuristicCreator,
    IRandomNumberGenerator Rng,
    ResolutionScope Registry) : IRoarNetOperationsProblem<TG, TS, TP>
    where TS : class, ISearchSpace<TG>
    where TP : class, IProblem<TG, TS>
{
    public RoarNetProblem(
        TP Problem,
        IOperator<Evaluation, TG> Evaluator,
        IOperator<Evaluation, TG> BoundsEvaluator,
        RoarNetMoveOperators<TG> ConstructionNeighborhood,
        RoarNetMoveOperators<TG> DestructionNeighborhood,
        RoarNetMoveOperators<TG> LocalNeighborhood,
        IOperator<Creation, TG> EmptyCreator,
        IOperator<Creation, TG> RandomCreator,
        IOperator<Creation, TG> HeuristicCreator,
        IRandomNumberGenerator Rng,
        ResolutionScope Registry) : this(
        Problem,
        Registry.Resolve<TG, TS, TP>(Evaluator, Problem),
        Registry.Resolve<TG, TS, TP>(BoundsEvaluator, Problem),
        ConstructionNeighborhood,
        DestructionNeighborhood,
        LocalNeighborhood,
        Registry.Resolve<TG, TS, TP>(EmptyCreator, Problem),
        Registry.Resolve<TG, TS, TP>(RandomCreator, Problem),
        Registry.Resolve<TG, TS, TP>(HeuristicCreator, Problem),
        Rng,
        Registry
    )
    { }

    // A box compares by reference, so counting the requests does not change the equality of the record.
    private readonly StrongBox<ulong> requestCount = new();

    public TP Problem { get; } = Problem;
    public TS SearchSpace { get; } = Problem.SearchSpace;

    public IRoarNetNeighborhood<TG> ConstructionNeighbourhood()
    {
        return new RoarNetNeighborhood<TG, TS, TP>(ConstructionNeighborhood, this, Registry, NextStream());
    }
    public IRoarNetNeighborhood<TG> DestructionNeighbourhood()
    {
        return new RoarNetNeighborhood<TG, TS, TP>(DestructionNeighborhood, this, Registry, NextStream());
    }
    public IRoarNetNeighborhood<TG> LocalNeighbourhood()
    {
        return new RoarNetNeighborhood<TG, TS, TP>(LocalNeighborhood, this, Registry, NextStream());
    }
    public IRoarNetSolution<TG> EmptySolution() => new RoarNetSolution<TG>(EmptyCreator.Create(1, NextStream())[0], this);
    public IRoarNetSolution<TG> RandomSolution() => new RoarNetSolution<TG>(RandomCreator.Create(1, NextStream())[0], this);
    public IRoarNetSolution<TG> HeuristicSolution() => new RoarNetSolution<TG>(HeuristicCreator.Create(1, NextStream())[0], this);
    public double? LowerBound(TG genotype) => BoundsEvaluator.Evaluate([genotype], NextStream())[0][0];
    public double? Objective(TG genotype) => Evaluator.Evaluate([genotype], NextStream())[0][0];

    public double? TryScore(Neighbors<TG> neighbor, double objectiveValue)
    {
        return Evaluator.TryScore(neighbor, objectiveValue, NextStream()) is [var score] ? score[0] : null;
    }

    private IRandomNumberGenerator NextStream() => Rng.Fork(requestCount.Value++);
}
