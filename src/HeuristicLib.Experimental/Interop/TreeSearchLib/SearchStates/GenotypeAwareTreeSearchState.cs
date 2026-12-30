using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.PartialProblems;

namespace HEAL.HeuristicLib.Interop.TreeSearchLib;

public abstract class GenotypeAwareTreeSearchState<T, TS, TP, TM> : TreeSearchState<TM>
    where TP : class, IPartialSolutionProblem<T, TS>
    where TS : class, ISearchSpace<T>
    where TM : IMove<T>
{
    public record TreeSearchContext(
        TP Problem,
        IExplorationExecutor<T> Neighborhood,
        IScoresMoves<T, TM> Evaluator,
        IEvaluationExecutor<T> BoundEvaluator,
        IScoresMoves<T, TM> MoveBoundEvaluator);


    private const int BranchBatchSize = 100;

    protected GenotypeAwareTreeSearchState(TreeSearchContext context)
    {
        Context = context;
    }

    protected GenotypeAwareTreeSearchState(GenotypeAwareTreeSearchState<T, TS, TP, TM> other) : this(other.Context) { }


    protected abstract T Genotype { get; }

    protected TreeSearchContext Context { get; }

    protected TP Problem => Context.Problem;
    protected IExplorationExecutor<T> Neighborhood => Context.Neighborhood;
    protected IScoresMoves<T, TM> Evaluator => Context.Evaluator;
    protected IEvaluationExecutor<T> BoundEvaluator => Context.BoundEvaluator;
    protected IScoresMoves<T, TM> MoveBoundEvaluator => Context.MoveBoundEvaluator;

    // A neighborhood hands out its moves without their type. Another kind of move than TM fails here.
    protected override IEnumerable<TM> Branches()
    {
        return Neighborhood.Explore(Genotype, BranchBatchSize, RandomNumberGenerator.NoRandom)
            .SelectMany(static neighbors => Enumerable.Range(0, neighbors.Count).Select(index => (TM)neighbors.GetMove(index)));
    }

    protected abstract override GenotypeAwareTreeSearchState<T, TS, TP, TM> Copy();
    protected abstract override GenotypeAwareTreeSearchState<T, TS, TP, TM> Branch(TM move);
}
