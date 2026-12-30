namespace HEAL.HeuristicLib.DynamicProblems;

/// <summary>
/// The settings of a <see cref="MovingPeaksProblem"/>. The three severities set how much a change moves the peaks and
/// alters their heights and widths, and are expected to be nonnegative.
/// </summary>
/// <remarks>
/// The problem rejects a <c>NaN</c> severity and a negative <see cref="ShiftSeverity"/>, which is a length. A negative
/// <see cref="HeightSeverity"/> or <see cref="WidthSeverity"/> mirrors the change.
/// </remarks>
public readonly record struct MovingPeaksParameters(
    int Dimension,
    int NumberOfPeaks,
    double LowerBound,
    double UpperBound,
    double MinHeight,
    double MaxHeight,
    double MinWidth,
    double MaxWidth,
    double ShiftSeverity,
    double HeightSeverity,
    double WidthSeverity
)
{
    /// <summary>
    /// The height every generated peak starts with, within [<see cref="MinHeight"/>, <see cref="MaxHeight"/>], or
    /// <see langword="null"/> to draw each start height uniformly from that range.
    /// </summary>
    public double? InitialHeight { get; init; }

    /// <summary>
    /// The correlation λ in [0, 1] between consecutive shifts of a peak. With 0 the shifts are uncorrelated; with 1 a
    /// peak keeps moving in the direction of its previous shift until it is reflected at a bound.
    /// </summary>
    public double Correlation { get; init; }
}

public static class MovingPeaksDefaults
{
    public static readonly ImmutableArray<int> Scenario2PeakCounts = [5, 10, 20, 50];

    public static readonly ImmutableArray<int> Scenario2Dimensions = [5, 10, 20, 50];

    /// <summary>
    /// Scenario 2 of the moving peaks benchmark: 10 cone-shaped peaks in [0, 100]^5 that start at height 50, with
    /// heights in [30, 70], widths in [1, 12], shift severity 1, height severity 7, width severity 1 and correlation 0.
    /// </summary>
    /// <remarks>
    /// The benchmark is described by Branke (1999), Memory Enhanced Evolutionary Algorithms for Changing Optimization
    /// Problems, Proceedings of the 1999 Congress on Evolutionary Computation, and scenario 2 by Branke (2002),
    /// Evolutionary Optimization in Dynamic Environments, Kluwer Academic Publishers. The scenario leaves the correlation
    /// λ open in [0, 1] (Yazdani, Omidvar, Cheng, Branke, Nguyen and Yao (2022), Benchmarking Continuous Dynamic
    /// Optimization: Survey and Generalized Test Suite, IEEE Transactions on Cybernetics 52(5)); this setting uses
    /// uncorrelated shifts.
    /// </remarks>
    public static MovingPeaksParameters Scenario2() => new(
        5, 10,
        0, 100,
        30, 70,
        1, 12,
        1.0, 7.0, 1.0
    )
    {
        InitialHeight = 50.0,
        Correlation = 0.0
    };

    // “Static landscape” control
    public static MovingPeaksParameters Scenario2_Static() => Scenario2() with
    {
        ShiftSeverity = 0.0,
        HeightSeverity = 0.0,
        WidthSeverity = 0.0
    };
}
