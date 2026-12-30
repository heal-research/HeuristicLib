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
/// </remarks>
public class TravelingSalesmanProblem(ITravelingSalesmanProblemData problemData)
    : PermutationProblem<TravelingSalesmanProblem>(SingleObjective.Minimize, CreateSearchSpace(problemData)),
      IRecommends<IOperator<Crossover, Permutation>>
{

    public TravelingSalesmanProblem() : this(new TravelingSalesmanCoordinatesData(DefaultProblemCoordinates)) { }
    public ITravelingSalesmanProblemData ProblemData { get; } = problemData;

    public bool TryCreateRecommendedOperator([NotNullWhen(true)] out IOperator<Crossover, Permutation>? recommendation)
    {
        recommendation = new OrderCrossover();
        return true;
    }

    public override ObjectiveVector Evaluate(Permutation solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        if (ProblemData is TravelingSalesmanDistanceMatrixProblemData data
            && solution.Count > 0
            && solution.Count <= data.Distances.Rows
            && solution.Count <= data.Distances.Columns)
        {
            return Evaluate(solution.AsSpan(), data.Distances);
        }

        if (ProblemData is TravelingSalesmanCoordinatesData coords
            && coords.GetType() == typeof(TravelingSalesmanCoordinatesData))
        {
            return coords.EvaluateTour(solution.AsSpan());
        }

        var tour = solution.AsSpan();
        var totalDistance = 0.0;
        for (var i = 0; i < tour.Length - 1; i++)
        {
            totalDistance += ProblemData.GetDistance(tour[i], tour[i + 1]);
        }

        totalDistance += ProblemData.GetDistance(tour[^1], tour[0]); // Return to the starting city

        return totalDistance;
    }

    // Reads the built-in matrix directly instead of through the interface, with the same distances in the same order.
    private static double Evaluate(ReadOnlySpan<int> tour, RealMatrix distances)
    {
        var matrix = distances.AsSpan();
        var columns = distances.Columns;
        var totalDistance = 0.0;
        var first = tour[0];
        var from = first;
        for (var i = 1; i < tour.Length; i++)
        {
            var to = tour[i];
            totalDistance += matrix[(from * columns) + to];
            from = to;
        }

        return totalDistance + matrix[(from * columns) + first];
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
