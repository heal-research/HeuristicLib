using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Problems.TravelingSalesman;

public sealed record TravelingSalesmanDistanceMatrixProblemData : ITravelingSalesmanProblemData
{
    public TravelingSalesmanDistanceMatrixProblemData(RealMatrix distances)
    {
        if (distances.Rows != distances.Columns)
            throw new ArgumentException("The distance matrix must be square.", nameof(distances));

        if (distances.Rows < 1)
            throw new ArgumentException("The distance matrix must have at least one city.", nameof(distances));

        Distances = distances;
    }

    public RealMatrix Distances { get; }

    public int NumberOfCities => Distances.Rows;

    public double GetDistance(int fromCity, int toCity) => Distances[fromCity, toCity];
}
