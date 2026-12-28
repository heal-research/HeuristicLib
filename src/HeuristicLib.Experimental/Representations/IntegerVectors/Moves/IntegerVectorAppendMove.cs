namespace HEAL.HeuristicLib.IntegerVectors;

/// <summary>Extends a partly built vector by one element.</summary>
public readonly record struct IntegerVectorAppendMove(int Value) : IMove<IntegerVector>
{
    public IntegerVector Apply(IntegerVector candidate) => new(candidate.Append(Value));
}
