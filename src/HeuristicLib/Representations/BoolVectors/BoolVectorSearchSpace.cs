using HEAL.HeuristicLib.Representations;

namespace HEAL.HeuristicLib.BoolVectors;

public record BoolVectorSearchSpace(int Length) : SearchSpace<BoolVector>
{
    public override bool Contains(BoolVector candidate) => candidate.Count == Length;

    public override ValueArray<ICandidateInvariant<BoolVector>> Invariants => [new BoolVectorLength(Length)];
}
