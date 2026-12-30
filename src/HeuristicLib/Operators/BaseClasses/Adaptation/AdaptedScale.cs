namespace HEAL.HeuristicLib.Operators;

/// <summary>A runtime factor applied to a configured base value.</summary>
public sealed class AdaptedScale : IAdaptation
{
    public double Factor { get; set; } = 1.0;

    public double Apply(double baseValue) => baseValue * Factor;
}
