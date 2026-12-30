using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Permutations;

namespace HEAL.HeuristicLib.TravelingSalesman;

/// <summary>
/// Finds a shortest closed tour that visits every city exactly once. The permutation lists the cities in visiting order,
/// and the tour returns from the last city to the first.
/// </summary>
/// <remarks>
/// The symmetric and asymmetric problem as described in Lawler, Lenstra, Rinnooy Kan and Shmoys (eds.) (1985), The
/// Traveling Salesman Problem: A Guided Tour of Combinatorial Optimization, Wiley. The distances come from the problem
/// data, which can follow the TSPLIB conventions of Reinelt (1991), TSPLIB: A Traveling Salesman Problem Library, ORSA
/// Journal on Computing 3(4).
/// <para>
/// Inversions (the 2-opt moves of Croes (1958), A Method for Solving Traveling-Salesman Problems, Operations Research
/// 6(6)), swaps and translocations (Or-opt moves for short segments) are scored by the change of the tour length. With
/// coordinates or a symmetric distance matrix each score reads a constant number of distances. Reversing a segment with
/// other data also reads the distances inside it. A derived problem that evaluates a tour in the same way overrides
/// <see cref="IMoveScoreProvider{TCandidate}.FindMoveScores{TMove}"/> to use the scores.
/// </para>
/// </remarks>
public class TravelingSalesmanProblem(ITravelingSalesmanProblemData problemData)
    : PermutationProblem<TravelingSalesmanProblem>(SingleObjective.Minimize, CreateSearchSpace(problemData)),
      IRecommends<IOperator<Crossover, Permutation>>,
      IScoresMoves<Permutation, InversionMove>,
      IScoresMoves<Permutation, SwapMove>,
      IScoresMoves<Permutation, TranslocationMove>
{
    private readonly TourScores scores = new(problemData);

    public TravelingSalesmanProblem() : this(new TravelingSalesmanCoordinatesData(DefaultProblemCoordinates)) { }
    public ITravelingSalesmanProblemData ProblemData { get; } = problemData;

    public bool TryCreateRecommendedOperator([NotNullWhen(true)] out IOperator<Crossover, Permutation>? recommendation)
    {
        recommendation = new OrderCrossover();
        return true;
    }

    public virtual IReadOnlyList<ObjectiveVector> ScoreMoves(
        Permutation current, ObjectiveVector quality, IReadOnlyList<InversionMove> moves)
    {
        return scores.GetChanges(current, moves).Select(change => new ObjectiveVector(quality[0] + change)).ToArray();
    }

    public virtual IReadOnlyList<ObjectiveVector> ScoreMoves(Permutation current, ObjectiveVector quality, IReadOnlyList<SwapMove> moves)
    {
        return moves.Select(move => new ObjectiveVector(quality[0] + scores.GetChange(current, move))).ToArray();
    }

    public virtual IReadOnlyList<ObjectiveVector> ScoreMoves(
        Permutation current, ObjectiveVector quality, IReadOnlyList<TranslocationMove> moves)
    {
        return moves.Select(move => new ObjectiveVector(quality[0] + scores.GetChange(current, move))).ToArray();
    }

    public override ObjectiveVector Evaluate(Permutation solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        if (ProblemData is TravelingSalesmanDistanceMatrixProblemData data)
            return Evaluate(solution, data.Distances);

        var totalDistance = 0.0;
        for (var i = 0; i < solution.Count - 1; i++)
        {
            totalDistance += ProblemData.GetDistance(solution[i], solution[i + 1]);
        }

        totalDistance += ProblemData.GetDistance(solution[^1], solution[0]); // Return to the starting city

        return totalDistance;
    }

    // Reads the built-in matrix directly instead of through the interface, with the same distances in the same order.
    private static double Evaluate(Permutation solution, RealMatrix distances)
    {
        var totalDistance = 0.0;
        for (var i = 0; i < solution.Count - 1; i++)
            totalDistance += distances[solution[i], solution[i + 1]];

        return totalDistance + distances[solution[^1], solution[0]];
    }

    private static PermutationSearchSpace CreateSearchSpace(ITravelingSalesmanProblemData problemData) => new(problemData.NumberOfCities);

    #region Default Instance

    public static TravelingSalesmanProblem CreateDefault()
    {
        var problemData = new TravelingSalesmanCoordinatesData(DefaultProblemCoordinates);

        return new TravelingSalesmanProblem(problemData);
    }

    private static readonly double[,] DefaultProblemCoordinates = new double[,] { { 100, 100 }, { 100, 200 }, { 100, 300 }, { 100, 400 }, { 200, 100 }, { 200, 200 }, { 200, 300 }, { 200, 400 }, { 300, 100 }, { 300, 200 }, { 300, 300 }, { 300, 400 }, { 400, 100 }, { 400, 200 }, { 400, 300 }, { 400, 400 } };

    #endregion

}
