using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Permutations;

namespace HEAL.HeuristicLib.QuadraticAssignment;

/// <summary>
/// Assigns each facility to a location so that the sum of flow(i, j) times distance(location of i, location of j) over
/// all facility pairs is minimal. The permutation maps each facility to its location.
/// </summary>
/// <remarks>
/// Described by Koopmans and Beckmann (1957), Assignment Problems and the Location of Economic Activities, Econometrica
/// 25(1). Their formulation also charges a linear cost for placing each facility at its location; this problem is the
/// case without that term.
/// </remarks>
public sealed class QuadraticAssignmentProblem(IQuadraticAssignmentProblemData problemData)
    : PermutationProblem<QuadraticAssignmentProblem>(SingleObjective.Minimize, new PermutationSearchSpace(problemData.Size)),
      IScoresMoves<Permutation, SwapMove>
{
    public IQuadraticAssignmentProblemData ProblemData { get; } = problemData;

    /// <summary>
    /// Scores swapping the locations of two facilities from the products that involve one of them, which are linear in the
    /// number of facilities where a full evaluation is quadratic.
    /// </summary>
    /// <remarks>
    /// Described by Burkard and Rendl (1984), A Thermodynamically Motivated Simulation Procedure for Combinatorial
    /// Optimization Problems, European Journal of Operational Research 17(2). The flows and distances may be asymmetric.
    /// </remarks>
    public IReadOnlyList<ObjectiveVector> ScoreMoves(Permutation current, ObjectiveVector quality, IReadOnlyList<SwapMove> moves)
    {
        return moves.Select(move => new ObjectiveVector(quality[0] + CostChange(current, move, ProblemData))).ToArray();
    }

    private static double CostChange(Permutation assignment, SwapMove move, IQuadraticAssignmentProblemData data)
    {
        var (first, second) = move;
        var (firstLocation, secondLocation) = (assignment[first], assignment[second]);
        if (first == second)
            return 0.0;

        // The two swapped facilities among themselves.
        var change = (data.GetFlow(first, first) - data.GetFlow(second, second))
            * (data.GetDistance(secondLocation, secondLocation) - data.GetDistance(firstLocation, firstLocation))
            + (data.GetFlow(first, second) - data.GetFlow(second, first))
            * (data.GetDistance(secondLocation, firstLocation) - data.GetDistance(firstLocation, secondLocation));

        // Each of them with every other facility, in both directions.
        for (var other = 0; other < assignment.Count; other++)
        {
            if (other == first || other == second)
                continue;

            var location = assignment[other];
            change += (data.GetFlow(first, other) - data.GetFlow(second, other))
                * (data.GetDistance(secondLocation, location) - data.GetDistance(firstLocation, location))
                + (data.GetFlow(other, first) - data.GetFlow(other, second))
                * (data.GetDistance(location, secondLocation) - data.GetDistance(location, firstLocation));
        }

        return change;
    }

    public override ObjectiveVector Evaluate(Permutation solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        // solution[facility] = location
        if (ProblemData is QuadraticAssignmentProblemData data && solution.Count == data.Size)
            return Evaluate(solution, data.Flows, data.Distances);

        var n = ProblemData.Size;
        var cost = 0.0;
        for (var i = 0; i < n; i++)
        {
            var li = solution[i];
            for (var j = 0; j < n; j++)
            {
                var lj = solution[j];
                cost += ProblemData.GetFlow(i, j) * ProblemData.GetDistance(li, lj);
            }
        }

        return cost;
    }

    // Reads the built-in matrices by row instead of through the interface, with the same products in the same order.
    private static double Evaluate(Permutation solution, RealMatrix flows, RealMatrix distances)
    {
        var cost = 0.0;
        for (var i = 0; i < solution.Count; i++)
        {
            var flowRow = flows.GetRow(i);
            var distanceRow = distances.GetRow(solution[i]);
            for (var j = 0; j < flowRow.Length; j++)
                cost += flowRow[j] * distanceRow[solution[j]];
        }

        return cost;
    }
}
