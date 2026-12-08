using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems.MetaOptimization;

public static class MetaOptimizationProblem
{
    extension<TCandidate, TSearchSpace, TProblem, TSearchState>(TProblem problem)
        where TCandidate : class
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : class, IProblem<TCandidate, TSearchSpace>
        where TSearchState : PopulationState<TCandidate>
    {
        public MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, TSearchState> AsMetaProblem(
            CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace> searchSpace,
            Func<CompositeCandidate<RealVector, IntegerVector>, IAlgorithm<TCandidate>> algBuilder)
        {
            return new MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, TSearchState>(problem, searchSpace, algBuilder);
        }
    }
}

public class MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, TSearchState> :
  SingleSolutionProblem<MetaOptimizationProblem<TCandidate, TSearchSpace, TProblem, TSearchState>, CompositeCandidate<RealVector, IntegerVector>, CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace>>
    where TCandidate : class
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
    where TSearchState : PopulationState<TCandidate>
{
    private readonly TProblem problem;
    private readonly Func<CompositeCandidate<RealVector, IntegerVector>, IAlgorithm<TCandidate>> algBuilder;

    public MetaOptimizationProblem(TProblem problem,
                                   CompositeSearchSpace<RealVector, BoundedRealVectorSearchSpace, IntegerVector, IntegerVectorSearchSpace> searchSpace,
                                   Func<CompositeCandidate<RealVector, IntegerVector>, IAlgorithm<TCandidate>> algBuilder) : base(problem.Objective, searchSpace)
    {
        this.problem = problem;
        this.algBuilder = algBuilder;
    }

    public override ObjectiveVector Evaluate(CompositeCandidate<RealVector, IntegerVector> solution, IRandomNumberGenerator random) => Evaluate(solution, random, CancellationToken.None);

    /// <remarks>
    /// The builder hands back an <see cref="IAlgorithm{TCandidate}"/>, which says nothing about the state a run
    /// yields, so the algorithm is resolved explicitly and its executor run.
    /// </remarks>
    public override ObjectiveVector Evaluate(CompositeCandidate<RealVector, IntegerVector> solution, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        var algorithm = ResolutionScope.Create(cancellationToken).Resolve<TCandidate, TSearchSpace, TProblem, TSearchState>(algBuilder(solution), problem);
        return algorithm.RunToCompletion(random, ct: cancellationToken).Population.EvaluatedCandidates.MinBy(x => x.ObjectiveVector, Objective.GetRequiredTotalOrder())?.ObjectiveVector ?? Objective.Worst;
    }
}
