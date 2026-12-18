using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Problems.QuadraticAssignment;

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
    : PermutationProblem<QuadraticAssignmentProblem>(SingleObjective.Minimize, new PermutationSearchSpace(problemData.Size))
{
    public IQuadraticAssignmentProblemData ProblemData { get; } = problemData;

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
