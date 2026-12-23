namespace HEAL.HeuristicLib.Problems.TravelingSalesman;

public class TravelingSalesmanCoordinatesData : ITravelingSalesmanProblemData
{
    private const double GeoPi = 3.141592;
    private const double GeoRadius = 6378.388;

    public TravelingSalesmanCoordinatesData(IReadOnlyList<(double X, double Y)> coordinates, DistanceMeasure measure = DistanceMeasure.Euclidean)
    {
        if (coordinates.Count < 1)
            throw new ArgumentException("The coordinates must have at least one city.");

        Coordinates = coordinates.ToImmutableArray();
        DistanceMeasure = measure;
    }

    public TravelingSalesmanCoordinatesData(double[,] coordinates, DistanceMeasure measure = DistanceMeasure.Euclidean)
    {
        if (coordinates.GetLength(1) != 2)
            throw new ArgumentException("The coordinates must have two columns.");
        if (coordinates.GetLength(0) < 1)
            throw new ArgumentException("The coordinates must have at least one city.");

        var data = new (double X, double Y)[coordinates.GetLength(0)];
        for (var i = 0; i < coordinates.GetLength(0); i++)
        {
            data[i] = (coordinates[i, 0], coordinates[i, 1]);
        }

        Coordinates = data.ToImmutableArray();
        DistanceMeasure = measure;
    }
    public ImmutableArray<(double X, double Y)> Coordinates { get; }
    public DistanceMeasure DistanceMeasure { get; }
    public int NumberOfCities => Coordinates.Length;

    /// <summary>
    /// The distance from <paramref name="fromCity"/> to <paramref name="toCity"/> under <see cref="DistanceMeasure"/>.
    /// </summary>
    /// <remarks>
    /// The distance from a city to itself is zero, as on the diagonal of a distance matrix, although the formula of the
    /// TSPLIB edge weight type GEO gives one for identical coordinates. Distinct cities keep the TSPLIB distance, also at
    /// identical coordinates.
    /// </remarks>
    public double GetDistance(int fromCity, int toCity)
    {
        var (x1, y1) = Coordinates[fromCity];
        var (x2, y2) = Coordinates[toCity];
        if (fromCity == toCity)
        {
            return 0.0;
        }

        return DistanceMeasure switch
        {
            DistanceMeasure.Att => AttDistance(x1, y1, x2, y2),
            DistanceMeasure.Direct => throw new ArgumentException("Direct distance measure requires distance matrix for distance calculation."),
            DistanceMeasure.Euclidean => EuclideanDistance(x1, y1, x2, y2),
            DistanceMeasure.Geo => GeoDistance(x1, y1, x2, y2),
            DistanceMeasure.Manhattan => ManhattanDistance(x1, y1, x2, y2),
            DistanceMeasure.Maximum => MaximumDistance(x1, y1, x2, y2),
            DistanceMeasure.RoundedEuclidean => Math.Round(EuclideanDistance(x1, y1, x2, y2), MidpointRounding.AwayFromZero),
            DistanceMeasure.UpperEuclidean => Math.Ceiling(EuclideanDistance(x1, y1, x2, y2)),
            DistanceMeasure.Chebyshev => ChebyshevDistance(x1, y1, x2, y2),
            _ => throw new InvalidOperationException("Distance measure is not known.")
        };
    }

    private static double AttDistance(double x1, double y1, double x2, double y2) => Math.Ceiling(Math.Sqrt(((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2)) / 10.0));

    private static double EuclideanDistance(double x1, double y1, double x2, double y2) => Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));

    // The TSPLIB formula for the edge weight type GEO with its constants. It gives one for identical coordinates.
    private static double GeoDistance(double x1, double y1, double x2, double y2)
    {
        var latitude1 = ConvertToRadian(x1);
        var longitude1 = ConvertToRadian(y1);
        var latitude2 = ConvertToRadian(x2);
        var longitude2 = ConvertToRadian(y2);

        var q1 = Math.Cos(longitude1 - longitude2);
        var q2 = Math.Cos(latitude1 - latitude2);
        var q3 = Math.Cos(latitude1 + latitude2);

        return (int)(GeoRadius * Math.Acos(0.5 * ((1.0 + q1) * q2 - (1.0 - q1) * q3)) + 1.0);
    }

    private static double ConvertToRadian(double x) => GeoPi * (Math.Truncate(x) + 5.0 * (x - Math.Truncate(x)) / 3.0) / 180.0;

    private static double ManhattanDistance(double x1, double y1, double x2, double y2) => Math.Round(Math.Abs(x1 - x2) + Math.Abs(y1 - y2), MidpointRounding.AwayFromZero);

    private static double MaximumDistance(double x1, double y1, double x2, double y2) => Math.Max(Math.Round(Math.Abs(x1 - x2), MidpointRounding.AwayFromZero), Math.Round(Math.Abs(y1 - y2), MidpointRounding.AwayFromZero));

    private static double ChebyshevDistance(double x1, double y1, double x2, double y2) => Math.Max(Math.Abs(x1 - x2), Math.Abs(y1 - y2));
}
