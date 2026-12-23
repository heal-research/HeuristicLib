using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Problems.TravelingSalesman;

public class TspData
{
    /// <summary>
    ///   The name of the instance
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    ///   Optional! The description of the instance
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    ///   The number of cities.
    /// </summary>
    public int Dimension { get; set; }

    /// <summary>
    ///   Specifies the distance measure that is to be used.
    /// </summary>
    public DistanceMeasure DistanceMeasure { get; set; }

    /// <summary>
    ///   Optional! The Distances are given in form of a distance matrix.
    /// </summary>
    /// <remarks>
    ///   Either this property or <see cref="Coordinates" /> needs to be specified.
    /// </remarks>
    public double[,]? Distances { get; set; }

    /// <summary>
    ///   Optional! A matrix of dimension [N, 2] where each row is one of the cities
    ///   and the columns represent x and y coordinates respectively.
    /// </summary>
    /// <remarks>
    ///   Either this property or <see cref="Distances" /> needs to be specified.
    ///   If no distance matrix is given, the Distances have to be calculated by the
    ///   specified distance measure. If a distance matrix is given in addition to the
    ///   coordinates, the distance matrix takes precedence and the coordinates are
    ///   for display only.
    /// </remarks>
    public double[,]? Coordinates { get; set; }

    /// <summary>
    ///   Optional! The best-known tour in path-encoding.
    /// </summary>
    public int[]? BestKnownTour { get; set; }

    /// <summary>
    ///   Optional! The quality of the best-known tour.
    /// </summary>
    public double? BestKnownQuality { get; set; }

    /// <summary>
    ///   Returns <see cref="Distances" /> when given, and otherwise calculates the distances from the coordinates.
    /// </summary>
    /// <returns>A full distance matrix between all cities.</returns>
    /// <exception cref="InvalidOperationException">
    ///   The distances do not hold one row and one column for each of the <see cref="Dimension" /> cities. Or there are
    ///   no distances, and the distance measure is <see cref="DistanceMeasure.Direct" /> or
    ///   <see cref="ToCoordinatesData" /> rejects the coordinates.
    /// </exception>
    public double[,] GetDistanceMatrix()
    {
        if (Distances is not null)
        {
            var (rows, columns) = (Distances.GetLength(0), Distances.GetLength(1));
            if (rows < 1 || rows != Dimension || columns != Dimension)
                throw new InvalidOperationException($"The distances must have one row and one column for each of the {Dimension} cities, and at least one city, but are {rows} by {columns}.");

            return Distances;
        }

        if (DistanceMeasure == DistanceMeasure.Direct)
            throw new InvalidOperationException("Direct distance measure requires a distance matrix.");

        var coordinates = ToCoordinatesData();
        var distances = new double[Dimension, Dimension];
        for (var i = 0; i < Dimension - 1; i++)
        {
            for (var j = i + 1; j < Dimension; j++)
            {
                distances[i, j] = coordinates.GetDistance(i, j);
                distances[j, i] = distances[i, j];
            }
        }

        return distances;
    }

    /// <exception cref="InvalidOperationException">
    ///   The coordinates are missing, or do not hold two columns and one row for each of the <see cref="Dimension" />
    ///   cities, or there is no city.
    /// </exception>
    public TravelingSalesmanCoordinatesData ToCoordinatesData()
    {
        if (Coordinates is null)
            throw new InvalidOperationException("The data holds no coordinates.");
        if (Coordinates.GetLength(0) < 1 || Coordinates.GetLength(1) != 2)
            throw new InvalidOperationException("The coordinates must have two columns and at least one row.");
        if (Coordinates.GetLength(0) != Dimension)
            throw new InvalidOperationException($"The data describes {Dimension} cities, but holds the coordinates of {Coordinates.GetLength(0)}.");

        return new TravelingSalesmanCoordinatesData(Coordinates, DistanceMeasure);
    }

    public TravelingSalesmanDistanceMatrixProblemData ToDistanceMatrixData()
    {
        var distanceMatrix = GetDistanceMatrix();

        return new TravelingSalesmanDistanceMatrixProblemData(new RealMatrix(distanceMatrix));
    }
}
