namespace HEAL.HeuristicLib;

public static class Population
{
    public static Population<TCandidate> From<TCandidate>(IEnumerable<TCandidate> candidates, IEnumerable<ObjectiveVector> fitnesses)
    {
        if (candidates is IReadOnlyList<TCandidate> candidateList && fitnesses is IReadOnlyList<ObjectiveVector> fitnessList)
        {
            var count = Math.Min(candidateList.Count, fitnessList.Count);
            var evaluated = new EvaluatedCandidate<TCandidate>[count];
            for (var i = 0; i < count; i++)
                evaluated[i] = new EvaluatedCandidate<TCandidate>(candidateList[i], fitnessList[i]);
            return new(ValueArray.FromOwnedArray(evaluated));
        }

        return new(candidates.Zip(fitnesses, EvaluatedCandidate.From).ToValueArray());
    }

    // The constructor keeps the value array without copying it again.
    public static Population<TCandidate> From<TCandidate>(IEnumerable<EvaluatedCandidate<TCandidate>> evaluatedCandidates)
    {
        return new(evaluatedCandidates.ToValueArray());
    }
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

    internal Population(ValueArray<EvaluatedCandidate<TCandidate>> evaluatedCandidates)
    {
        EvaluatedCandidates = evaluatedCandidates;
    }
}
