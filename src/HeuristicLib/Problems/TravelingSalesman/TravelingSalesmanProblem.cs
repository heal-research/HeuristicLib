using System.Diagnostics.CodeAnalysis;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Problems.TravelingSalesman;

/// <summary>
/// Finds a shortest closed tour that visits every city exactly once. The permutation lists the cities in visiting order,
/// and the tour returns from the last city to the first.
/// </summary>
/// <remarks>
/// The symmetric and asymmetric problem as described by Lawler, Lenstra, Rinnooy Kan and Shmoys (1985), The Traveling
/// Salesman Problem: A Guided Tour of Combinatorial Optimization, Wiley. The distances come from the problem data, which
/// can follow the TSPLIB conventions of Reinelt (1991), TSPLIB: A Traveling Salesman Problem Library, ORSA Journal on
/// Computing 3(4).
/// </remarks>
public class TravelingSalesmanProblem(ITravelingSalesmanProblemData problemData)
    : PermutationProblem<TravelingSalesmanProblem>(SingleObjective.Minimize, GetEncoding(problemData)),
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
        var totalDistance = 0.0;
        for (var i = 0; i < solution.Count - 1; i++)
        {
            totalDistance += ProblemData.GetDistance(solution[i], solution[i + 1]);
        }

        totalDistance += ProblemData.GetDistance(solution[^1], solution[0]); // Return to the starting city

        return totalDistance;
    }

    private static PermutationSearchSpace GetEncoding(ITravelingSalesmanProblemData problemData) => new(problemData.NumberOfCities);

    #region Default Instance

    public static TravelingSalesmanProblem CreateDefault()
    {
        var problemData = new TravelingSalesmanCoordinatesData(DefaultProblemCoordinates);

        return new TravelingSalesmanProblem(problemData);
    }

    private static readonly double[,] DefaultProblemCoordinates = new double[,] { { 100, 100 }, { 100, 200 }, { 100, 300 }, { 100, 400 }, { 200, 100 }, { 200, 200 }, { 200, 300 }, { 200, 400 }, { 300, 100 }, { 300, 200 }, { 300, 300 }, { 300, 400 }, { 400, 100 }, { 400, 200 }, { 400, 300 }, { 400, 400 } };

    #endregion

}
