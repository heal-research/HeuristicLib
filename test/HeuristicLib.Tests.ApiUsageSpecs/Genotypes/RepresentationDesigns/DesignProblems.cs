using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using Mixed = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;
using MixedSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes.RepresentationDesigns;

// Problems the design specs share. A design prototype is exploratory: it lives next to its specs until a design is chosen.

// Cities lie on a line. Carrying items earns their profit, and each carried unit of weight makes every step dearer.
internal sealed class ThiefProblem(int cities, int items)
    : Problem<ThiefProblem, CompositeCandidate<Permutation, BoolVector>, CompositeSearchSpace<Permutation, PermutationSearchSpace, BoolVector, BoolVectorSearchSpace>>(
        SingleObjective.Maximize, new CompositeSearchSpace<Permutation, PermutationSearchSpace, BoolVector, BoolVectorSearchSpace>(new PermutationSearchSpace(cities), new BoolVectorSearchSpace(items)))
{
    public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<CompositeCandidate<Permutation, BoolVector>> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return [.. candidates.Select(candidate => new ObjectiveVector(Score(candidate)))];
    }

    public static double Score(CompositeCandidate<Permutation, BoolVector> candidate)
    {
        var (tour, packing) = candidate;
        var weight = packing.Count(isPacked => isPacked);
        var distance = tour.Select((city, position) => Math.Abs(city - tour[(position + 1) % tour.Count])).Sum();
        return 3.0 * weight - distance * (1 + 0.1 * weight);
    }
}

// A problem whose candidates a test only varies, never evaluates.
internal sealed class UnevaluatedProblem<TCandidate, TSearchSpace>(TSearchSpace searchSpace) : IProblem<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public TSearchSpace SearchSpace { get; } = searchSpace;

    public ObjectiveDirections Objective => SingleObjective.Minimize;

    public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        throw new InvalidOperationException("This test does not evaluate.");
    }
}

// The tour of a traveling salesman problem paced by one speed factor: a faster pace shortens the travel time.
internal sealed class PacedTourProblem(TravelingSalesmanProblem tours)
    : Problem<PacedTourProblem, Mixed, MixedSpace>(SingleObjective.Minimize, new MixedSpace(tours.SearchSpace, new BoundedRealVectorSearchSpace(1, 0.5, 2.0)))
{
    public TravelingSalesmanProblem Tours { get; } = tours;

    public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<Mixed> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return [.. candidates.Select(candidate => new ObjectiveVector(Tours.Evaluate(candidate.Part1, random, cancellationToken)[0] / candidate.Part2[0]))];
    }
}
