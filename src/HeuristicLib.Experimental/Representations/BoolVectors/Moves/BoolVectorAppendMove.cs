namespace HEAL.HeuristicLib.BoolVectors;

/// <summary>Extends a partly built vector by one element.</summary>
public readonly record struct BoolVectorAppendMove(bool Value) : IMove<BoolVector>
{
    public BoolVector Apply(BoolVector candidate) => new(candidate.Append(Value));
}
