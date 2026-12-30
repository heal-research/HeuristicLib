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
public sealed class QuadraticAssignmentProblem
    : PermutationProblem<QuadraticAssignmentProblem>
{
    private readonly QuadraticAssignmentProblemData? matrixData;
    private readonly int[]? sparseRowStarts;
    private readonly int[]? sparseCols;
    private readonly double[]? sparseFlows;

    public QuadraticAssignmentProblem(IQuadraticAssignmentProblemData problemData)
        : base(SingleObjective.Minimize, new PermutationSearchSpace(problemData.Size))
    {
        ProblemData = problemData;
        if (problemData is QuadraticAssignmentProblemData data)
        {
            matrixData = data;
            if (AreAllFinite(data.Distances))
                BuildSparseFlows(data.Flows, out sparseRowStarts, out sparseCols, out sparseFlows);
        }
    }

    public IQuadraticAssignmentProblemData ProblemData { get; }

    public override ObjectiveVector Evaluate(Permutation solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        // solution[facility] = location
        if (matrixData is not null && solution.Count == matrixData.Size)
        {
            return sparseRowStarts is not null
                ? EvaluateSparse(solution.AsSpan(), sparseRowStarts, sparseCols!, sparseFlows!, matrixData.Distances)
                : Evaluate(solution.AsSpan(), matrixData.Flows, matrixData.Distances);
        }

        var perm = solution.AsSpan();
        var n = ProblemData.Size;
        var cost = 0.0;
        for (var i = 0; i < n; i++)
        {
            var li = perm[i];
            for (var j = 0; j < n; j++)
            {
                var lj = perm[j];
                cost += ProblemData.GetFlow(i, j) * ProblemData.GetDistance(li, lj);
            }
        }

        return cost;
    }

    // Skips zero-flow entries when all distances are finite (0 * finite == 0), keeping the exact same summation order.
    private static double EvaluateSparse(ReadOnlySpan<int> perm, int[] rowStarts, int[] cols, double[] flows, RealMatrix distances)
    {
        var cost = 0.0;
        for (var i = 0; i < perm.Length; i++)
        {
            var start = rowStarts[i];
            var end = rowStarts[i + 1];
            if (start == end)
                continue;

            var distanceRow = distances.GetRow(perm[i]);
            for (var idx = start; idx < end; idx++)
                cost += flows[idx] * distanceRow[perm[cols[idx]]];
        }

        return cost;
    }

    // Reads the built-in matrices by row instead of through the interface, with the same products in the same order.
    private static double Evaluate(ReadOnlySpan<int> perm, RealMatrix flows, RealMatrix distances)
    {
        var cost = 0.0;
        for (var i = 0; i < perm.Length; i++)
        {
            var flowRow = flows.GetRow(i);
            var distanceRow = distances.GetRow(perm[i]);
            for (var j = 0; j < flowRow.Length; j++)
                cost += flowRow[j] * distanceRow[perm[j]];
        }

        return cost;
    }

    private static bool AreAllFinite(RealMatrix matrix)
    {
        for (var i = 0; i < matrix.Rows; i++)
        {
            var row = matrix.GetRow(i);
            for (var j = 0; j < row.Length; j++)
            {
                if (!double.IsFinite(row[j]))
                    return false;
            }
        }

        return true;
    }

    private static void BuildSparseFlows(RealMatrix flows, out int[]? rowStarts, out int[]? cols, out double[]? values)
    {
        var n = flows.Rows;
        var nonZeroCount = 0;
        for (var i = 0; i < n; i++)
        {
            var row = flows.GetRow(i);
            for (var j = 0; j < row.Length; j++)
            {
#pragma warning disable S1244 // exact zero check: only exact 0.0 * finite is guaranteed to add nothing
                if (row[j] != 0.0)
#pragma warning restore S1244
                    nonZeroCount++;
            }
        }

        if ((long)nonZeroCount * 2 >= (long)n * n)
        {
            rowStarts = null;
            cols = null;
            values = null;
            return;
        }

        rowStarts = new int[n + 1];
        cols = new int[nonZeroCount];
        values = new double[nonZeroCount];
        var cursor = 0;
        for (var i = 0; i < n; i++)
        {
            rowStarts[i] = cursor;
            var row = flows.GetRow(i);
            for (var j = 0; j < row.Length; j++)
            {
                var flow = row[j];
#pragma warning disable S1244 // exact zero check: only exact 0.0 * finite is guaranteed to add nothing
                if (flow != 0.0)
#pragma warning restore S1244
                {
                    cols[cursor] = j;
                    values[cursor] = flow;
                    cursor++;
                }
            }
        }

        rowStarts[n] = cursor;
    }
}
