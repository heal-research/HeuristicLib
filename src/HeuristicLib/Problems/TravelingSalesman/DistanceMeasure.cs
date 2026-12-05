namespace HEAL.HeuristicLib.Problems.TravelingSalesman;

/// <summary>
/// How the distance between two cities is computed from their coordinates.
/// </summary>
/// <remarks>
/// The rounded measures follow the edge weight types of Reinelt (1991), TSPLIB: A Traveling Salesman Problem Library,
/// ORSA Journal on Computing 3(4), as specified in Reinelt (1995), TSPLIB 95, Universität Heidelberg, where
/// nint(x) = (int)(x + 0.5).
/// </remarks>
public enum DistanceMeasure
{
    /// <summary>Distances are given as a matrix, as for the TSPLIB edge weight type EXPLICIT.</summary>
    Direct,

    /// <summary>The unrounded Euclidean distance.</summary>
    Euclidean,

    /// <summary>The Euclidean distance rounded by nint, the TSPLIB edge weight type EUC_2D.</summary>
    RoundedEuclidean,

    /// <summary>The Euclidean distance rounded up, the TSPLIB edge weight type CEIL_2D.</summary>
    UpperEuclidean,

    /// <summary>
    /// The geographical distance on an idealized sphere with radius 6378.388 km, the TSPLIB edge weight type GEO.
    /// Coordinates are latitude and longitude in DDD.MM format, and the distance is truncated after adding one.
    /// </summary>
    Geo,

    /// <summary>The Manhattan distance rounded by nint, the TSPLIB edge weight type MAN_2D.</summary>
    Manhattan,

    /// <summary>
    /// The larger of the two nint-rounded absolute coordinate differences, the TSPLIB edge weight type MAX_2D.
    /// </summary>
    Maximum,

    /// <summary>
    /// The pseudo-Euclidean distance sqrt((xd^2 + yd^2) / 10) rounded up, the TSPLIB edge weight type ATT.
    /// </summary>
    Att,

    /// <summary>The unrounded Chebyshev distance.</summary>
    Chebyshev
}
