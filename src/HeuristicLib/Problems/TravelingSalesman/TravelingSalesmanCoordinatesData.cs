using System.Runtime.InteropServices;

namespace HEAL.HeuristicLib.TravelingSalesman;

public class TravelingSalesmanCoordinatesData : ITravelingSalesmanProblemData
{
    private const double GeoPi = 3.141592;
    private const double GeoRadius = 6378.388;

    private readonly (double Lat, double Lon)[]? geoRadians;

    public TravelingSalesmanCoordinatesData(IReadOnlyList<(double X, double Y)> coordinates, DistanceMeasure measure = DistanceMeasure.Euclidean)
    {
        if (coordinates.Count < 1)
            throw new ArgumentException("The coordinates must have at least one city.");

        Coordinates = coordinates.ToImmutableArray();
        DistanceMeasure = measure;
        if (measure == DistanceMeasure.Geo)
            geoRadians = PrecomputeGeoRadians(Coordinates.AsSpan());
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

        Coordinates = ImmutableCollectionsMarshal.AsImmutableArray(data);
        DistanceMeasure = measure;
        if (measure == DistanceMeasure.Geo)
            geoRadians = PrecomputeGeoRadians(Coordinates.AsSpan());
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
            DistanceMeasure.Geo => GeoDistanceRadians(geoRadians![fromCity], geoRadians[toCity]),
            DistanceMeasure.Manhattan => ManhattanDistance(x1, y1, x2, y2),
            DistanceMeasure.Maximum => MaximumDistance(x1, y1, x2, y2),
            DistanceMeasure.RoundedEuclidean => Math.Round(EuclideanDistance(x1, y1, x2, y2), MidpointRounding.AwayFromZero),
            DistanceMeasure.UpperEuclidean => Math.Ceiling(EuclideanDistance(x1, y1, x2, y2)),
            DistanceMeasure.Chebyshev => ChebyshevDistance(x1, y1, x2, y2),
            _ => throw new InvalidOperationException("Distance measure is not known.")
        };
    }

    internal double EvaluateTour(ReadOnlySpan<int> tour)
    {
        var n = tour.Length;
        if (n <= 1)
        {
            // Trigger bounds/measure checks on the single city, matching GetDistance(tour[^1], tour[0]).
            return GetDistance(tour[0], tour[0]);
        }

        var coords = Coordinates.AsSpan();
        return DistanceMeasure switch
        {
            DistanceMeasure.Euclidean => EvaluateTourCore<EuclideanMeasure>(tour, coords),
            DistanceMeasure.RoundedEuclidean => EvaluateTourCore<RoundedEuclideanMeasure>(tour, coords),
            DistanceMeasure.Geo => EvaluateGeoTour(tour, geoRadians!),
            DistanceMeasure.Att => EvaluateTourCore<AttMeasure>(tour, coords),
            DistanceMeasure.Manhattan => EvaluateTourCore<ManhattanMeasure>(tour, coords),
            DistanceMeasure.UpperEuclidean => EvaluateTourCore<UpperEuclideanMeasure>(tour, coords),
            DistanceMeasure.Maximum => EvaluateTourCore<MaximumMeasure>(tour, coords),
            DistanceMeasure.Chebyshev => EvaluateTourCore<ChebyshevMeasure>(tour, coords),
            _ => EvaluateFallback(tour)
        };
    }

    private double EvaluateFallback(ReadOnlySpan<int> tour)
    {
        var total = 0.0;
        for (var i = 0; i < tour.Length - 1; i++)
            total += GetDistance(tour[i], tour[i + 1]);
        return total + GetDistance(tour[^1], tour[0]);
    }

    private static double EvaluateTourCore<TMeasure>(ReadOnlySpan<int> tour, ReadOnlySpan<(double X, double Y)> coords)
        where TMeasure : struct, ICoordinateDistanceMeasure
    {
        var total = 0.0;
        var (fx, fy) = coords[tour[0]];
        var (px, py) = (fx, fy);
        for (var i = 1; i < tour.Length; i++)
        {
            var (cx, cy) = coords[tour[i]];
            total += TMeasure.Compute(px, py, cx, cy);
            px = cx;
            py = cy;
        }

        return total + TMeasure.Compute(px, py, fx, fy);
    }

    private static double EvaluateGeoTour(ReadOnlySpan<int> tour, (double Lat, double Lon)[] rads)
    {
        var total = 0.0;
        var first = rads[tour[0]];
        var prev = first;
        for (var i = 1; i < tour.Length; i++)
        {
            var curr = rads[tour[i]];
            total += GeoDistanceRadians(prev, curr);
            prev = curr;
        }

        return total + GeoDistanceRadians(prev, first);
    }

    private interface ICoordinateDistanceMeasure
    {
        static abstract double Compute(double x1, double y1, double x2, double y2);
    }

    private readonly struct EuclideanMeasure : ICoordinateDistanceMeasure
    {
        public static double Compute(double x1, double y1, double x2, double y2) => EuclideanDistance(x1, y1, x2, y2);
    }

    private readonly struct RoundedEuclideanMeasure : ICoordinateDistanceMeasure
    {
        public static double Compute(double x1, double y1, double x2, double y2)
        {
            return Math.Round(EuclideanDistance(x1, y1, x2, y2), MidpointRounding.AwayFromZero);
        }
    }

    private readonly struct AttMeasure : ICoordinateDistanceMeasure
    {
        public static double Compute(double x1, double y1, double x2, double y2) => AttDistance(x1, y1, x2, y2);
    }

    private readonly struct ManhattanMeasure : ICoordinateDistanceMeasure
    {
        public static double Compute(double x1, double y1, double x2, double y2) => ManhattanDistance(x1, y1, x2, y2);
    }

    private readonly struct UpperEuclideanMeasure : ICoordinateDistanceMeasure
    {
        public static double Compute(double x1, double y1, double x2, double y2) => Math.Ceiling(EuclideanDistance(x1, y1, x2, y2));
    }

    private readonly struct MaximumMeasure : ICoordinateDistanceMeasure
    {
        public static double Compute(double x1, double y1, double x2, double y2) => MaximumDistance(x1, y1, x2, y2);
    }

    private readonly struct ChebyshevMeasure : ICoordinateDistanceMeasure
    {
        public static double Compute(double x1, double y1, double x2, double y2) => ChebyshevDistance(x1, y1, x2, y2);
    }

    private static (double Lat, double Lon)[] PrecomputeGeoRadians(ReadOnlySpan<(double X, double Y)> coords)
    {
        var rads = new (double Lat, double Lon)[coords.Length];
        for (var i = 0; i < coords.Length; i++)
            rads[i] = (ConvertToRadian(coords[i].X), ConvertToRadian(coords[i].Y));
        return rads;
    }

    private static double AttDistance(double x1, double y1, double x2, double y2) => Math.Ceiling(Math.Sqrt(((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2)) / 10.0));

    private static double EuclideanDistance(double x1, double y1, double x2, double y2) => Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));

    // The TSPLIB formula for the edge weight type GEO with its constants. It gives one for identical coordinates.
    private static double GeoDistanceRadians((double Lat, double Lon) a, (double Lat, double Lon) b)
    {
        var q1 = Math.Cos(a.Lon - b.Lon);
        var q2 = Math.Cos(a.Lat - b.Lat);
        var q3 = Math.Cos(a.Lat + b.Lat);

        return (int)(GeoRadius * Math.Acos(0.5 * ((1.0 + q1) * q2 - (1.0 - q1) * q3)) + 1.0);
    }

    private static double ConvertToRadian(double x) => GeoPi * (Math.Truncate(x) + 5.0 * (x - Math.Truncate(x)) / 3.0) / 180.0;

    private static double ManhattanDistance(double x1, double y1, double x2, double y2) => Math.Round(Math.Abs(x1 - x2) + Math.Abs(y1 - y2), MidpointRounding.AwayFromZero);

    private static double MaximumDistance(double x1, double y1, double x2, double y2) => Math.Max(Math.Round(Math.Abs(x1 - x2), MidpointRounding.AwayFromZero), Math.Round(Math.Abs(y1 - y2), MidpointRounding.AwayFromZero));

    private static double ChebyshevDistance(double x1, double y1, double x2, double y2) => Math.Max(Math.Abs(x1 - x2), Math.Abs(y1 - y2));
}
