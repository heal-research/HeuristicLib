using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Algorithms;

public static class Population
{
    public static Population<TCandidate> From<TCandidate>(IEnumerable<TCandidate> candidates, IEnumerable<ObjectiveVector> fitnesses) => new([.. candidates.Zip(fitnesses, EvaluatedCandidate.From)]);

    // The constructor keeps the value array without copying it again.
    public static Population<TCandidate> From<TCandidate>(IEnumerable<EvaluatedCandidate<TCandidate>> evaluatedCandidates) => new(evaluatedCandidates.ToValueArray());
}

public record Population<TCandidate>
{
    public ValueArray<EvaluatedCandidate<TCandidate>> EvaluatedCandidates { get; init; }

    public ValueArray<TCandidate> Candidates
    {
        get
        {
            var evaluatedCandidates = EvaluatedCandidates.AsSpan();
            var candidates = new TCandidate[evaluatedCandidates.Length];
            for (var i = 0; i < candidates.Length; i++)
                candidates[i] = evaluatedCandidates[i].Candidate;
            return ValueArray.FromOwnedArray(candidates);
        }
    }

    public Population(params IReadOnlyList<EvaluatedCandidate<TCandidate>> evaluatedCandidates)
    {
        EvaluatedCandidates = evaluatedCandidates.ToValueArray();
    }
}
