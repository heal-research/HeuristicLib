using HEAL.HeuristicLib.Encodings.Vectors;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Encodings.RealVectors;

/// <summary>
/// The candidate has the given number of elements.
/// </summary>
public sealed record RealVectorLength(int Length) : ICandidateInvariant<RealVector>
{
    public string Name => $"Length({Length})";

    public bool Holds(RealVector candidate) => candidate.Count == Length;
}

/// <summary>
/// Every element of the candidate lies within the given bounds. Each bound is a vector of length one, applying to
/// every element, or of the candidate's own length.
/// </summary>
/// <remarks>
/// Tighter bounds entail looser ones, so an operator that produces candidates within a narrower box satisfies a
/// search space with a wider one, while a narrower search space is not satisfied by a wider guarantee.
/// </remarks>
public sealed record RealVectorBounds(RealVector Minimum, RealVector Maximum) : ICandidateInvariant<RealVector>
{
    public string Name => $"Bounds([{string.Join(", ", Minimum)}], [{string.Join(", ", Maximum)}])";

    public bool Holds(RealVector candidate) => (candidate >= Minimum).All() && (candidate <= Maximum).All();

    public bool Implies(ICandidateInvariant<RealVector> other)
    {
        // Bounds for vectors of another length entail nothing.
        return other is RealVectorBounds bounds
            && Vector.AreBroadcastable(Minimum, bounds.Minimum) && (Minimum >= bounds.Minimum).All()
            && Vector.AreBroadcastable(Maximum, bounds.Maximum) && (Maximum <= bounds.Maximum).All();
    }
}
