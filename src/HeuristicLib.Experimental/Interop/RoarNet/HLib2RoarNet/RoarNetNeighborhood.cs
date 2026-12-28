using HEAL.HeuristicLib.Composition;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Interop.RoarNet;

public interface IRoarNetNeighborhood<TG> : Neighbourhood
{
    IEnumerable<IRoarNetMove<TG>> Moves(IRoarNetSolution<TG> solution);
    IRoarNetMove<TG>? RandomMove(IRoarNetSolution<TG> solution);
    IEnumerable<IRoarNetMove<TG>> RandomMoveWithOutReplacement(IRoarNetSolution<TG> solution);
}

/// <summary>The operators behind one ROAR-NET neighbourhood.</summary>
/// <param name="Neighborhood">Lists the moves.</param>
/// <param name="Mutator">Draws one random move. Without it, a random move is the first one of the shuffled list.</param>
public sealed record RoarNetMoveOperators<TG>(IOperator<Exploration, TG> Neighborhood, IOperator<Mutation, TG>? Mutator = null);

public sealed class RoarNetNeighborhood<TG, TS, TP>(
    RoarNetMoveOperators<TG> operators,
    IRoarNetOperationsProblem<TG, TS, TP> problem,
    ResolutionScope scope,
    IRandomNumberGenerator rng)
    : IRoarNetNeighborhood<TG>
    where TS : class, ISearchSpace<TG>
    where TP : class, IProblem<TG, TS>
{
    private const int BatchSize = 100;

    private readonly IExplorationExecutor<TG> neighborhood = scope.For<TG, TS, TP>(problem.Problem).Resolve(operators.Neighborhood);
    private readonly IExplorationExecutor<TG> shuffledNeighborhood = scope.For<TG, TS, TP>(problem.Problem)
        .Resolve(operators.Neighborhood.Shuffled());
    private readonly IMutationExecutor<TG>? mutator = scope.For<TG, TS, TP>(problem.Problem).ResolveOptional(operators.Mutator);
    private ulong requestCount;

    public IRoarNetSolution<TG> ApplyMove(IMove<TG> move, IRoarNetSolution<TG> solution)
    {
        return new RoarNetSolution<TG>(move.Apply(solution.Genotype), problem);
    }

    public IEnumerable<IRoarNetMove<TG>> Moves(IRoarNetSolution<TG> solution)
    {
        return neighborhood.Explore(solution.Genotype, BatchSize, NextStream()).SelectMany(MakeMoves);
    }

    public IRoarNetMove<TG>? RandomMove(IRoarNetSolution<TG> solution)
    {
        if (mutator is null)
            return RandomMoveWithOutReplacement(solution).FirstOrDefault();

        var neighbors = mutator.DrawNeighbors(solution.Genotype, 1, NextStream());
        return neighbors.GetMove(0) is NoMove<TG> ? null : MakeMoves(neighbors).First();
    }

    public IEnumerable<IRoarNetMove<TG>> RandomMoveWithOutReplacement(IRoarNetSolution<TG> solution)
    {
        return shuffledNeighborhood.Explore(solution.Genotype, BatchSize, NextStream()).SelectMany(MakeMoves);
    }

    internal double? TryScore(Neighbors<TG> neighbor, double objectiveValue) => problem.TryScore(neighbor, objectiveValue);

    private IEnumerable<IRoarNetMove<TG>> MakeMoves(Neighbors<TG> neighbors)
    {
        return Enumerable.Range(0, neighbors.Count)
            .Select(index => (IRoarNetMove<TG>)new RoarNetMove<TG, TS, TP>(neighbors.Select([index]), this));
    }

    private IRandomNumberGenerator NextStream() => rng.Fork(requestCount++);
}
