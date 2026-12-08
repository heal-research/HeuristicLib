using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>
/// The whole candidate as its own component, for code written against a component of a candidate when the candidate
/// itself is meant.
/// </summary>
public sealed record WholeCandidate<TCandidate, TSearchSpace> : ICandidateComponent<TCandidate, TSearchSpace, TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public static WholeCandidate<TCandidate, TSearchSpace> Instance { get; } = new();

    public string Name => "Candidate";

    public TCandidate Get(TCandidate composite) => composite;

    public TCandidate With(TCandidate composite, TCandidate component) => component;

    public TSearchSpace SearchSpace(TSearchSpace searchSpace) => searchSpace;
}
