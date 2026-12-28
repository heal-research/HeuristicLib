namespace HEAL.HeuristicLib.RealVectors;

/// <summary>Extends a partly built vector by one element.</summary>
public readonly record struct RealVectorAppendMove(double Value) : IMove<RealVector>
{
    public RealVector Apply(RealVector candidate) => new(candidate.Append(Value));
}
