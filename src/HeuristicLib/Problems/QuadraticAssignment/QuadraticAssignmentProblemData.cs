using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Problems.QuadraticAssignment;

public interface IQuadraticAssignmentProblemData
{
    int Size { get; }
    double GetFlow(int facilityA, int facilityB);
    double GetDistance(int locationA, int locationB);
}

public sealed record QuadraticAssignmentProblemData : IQuadraticAssignmentProblemData
{
    public QuadraticAssignmentProblemData(RealMatrix flows, RealMatrix distances)
    {
        var flowSize = ValidateSquare(flows, nameof(flows));
        var distanceSize = ValidateSquare(distances, nameof(distances));
        if (flowSize != distanceSize)
            throw new ArgumentException("Flows and distances must have the same size.", nameof(distances));

        Flows = flows;
        Distances = distances;
    }

    public RealMatrix Flows { get; }
    public RealMatrix Distances { get; }
    public int Size => Flows.Rows;

    public double GetFlow(int facilityA, int facilityB) => Flows[facilityA, facilityB];
    public double GetDistance(int locationA, int locationB) => Distances[locationA, locationB];

    private static int ValidateSquare(RealMatrix matrix, string parameterName)
    {
        if (matrix.Rows != matrix.Columns)
            throw new ArgumentException("The matrix must be square.", parameterName);

        return matrix.Rows;
    }
}
