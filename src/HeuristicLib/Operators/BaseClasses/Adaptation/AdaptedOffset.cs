namespace HEAL.HeuristicLib.Operators;

/// <summary>A runtime offset added to a configured base value.</summary>
public sealed class AdaptedOffset : IAdaptation
{
    public double Offset { get; set; }

    public double Apply(double baseValue) => baseValue + Offset;
}
