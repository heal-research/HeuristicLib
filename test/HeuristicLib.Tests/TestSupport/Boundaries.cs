namespace HEAL.HeuristicLib.Tests.TestSupport;

/// <summary>
/// Adjacent representable values around the unit interval, as constants so they can appear in <c>InlineData</c>.
/// </summary>
public static class Boundaries
{
    public const double JustBelowZero = -double.Epsilon;
    public const double JustAboveZero = double.Epsilon;
    public const double JustBelowOne = 0.99999999999999989;
    public const double JustAboveOne = 1.0000000000000002;
}
