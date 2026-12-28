using HEAL.HeuristicLib.CompositeCandidates;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.MetaOptimization;

public class EmptyMetaOptProblem : IProblem<CompositeCandidate<RealVector, IntegerVector>, CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace>>
{
    public EmptyMetaOptProblem(CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace> searchSpace)
    {
        SearchSpace = searchSpace;
    }

    public CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace> SearchSpace { get; }

    public ObjectiveDirections Objective => throw new NotSupportedException("The empty meta optimization problem has no objective.");

    public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<CompositeCandidate<RealVector, IntegerVector>> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("The empty meta optimization problem does not support evaluation.");
}
