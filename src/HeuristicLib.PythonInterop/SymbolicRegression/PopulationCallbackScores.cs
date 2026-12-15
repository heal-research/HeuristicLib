using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.PythonInterop;

internal static class PopulationCallbackScores
{
    internal static ObjectiveVector[] Convert(double[]?[]? rows, int candidateCount, int dimension)
    {
        if (rows is null)
            throw new InvalidOperationException("The population callback returned null.");
        if (rows.Length != candidateCount)
            throw new InvalidOperationException($"The population callback returned {rows.Length} rows for {candidateCount} candidates.");

        var results = new ObjectiveVector[candidateCount];
        for (var i = 0; i < results.Length; i++)
        {
            var row = rows[i] ?? throw new InvalidOperationException($"Population callback row {i} is null.");
            if (row.Length != dimension)
                throw new InvalidOperationException($"Population callback row {i} has {row.Length} objectives, expected {dimension}.");
            results[i] = row;
        }
        return results;
    }
}
