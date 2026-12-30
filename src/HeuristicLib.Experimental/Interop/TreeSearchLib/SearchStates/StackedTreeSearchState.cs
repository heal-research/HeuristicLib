using HEAL.HeuristicLib.PartialProblems;
using TreesearchLib;

namespace HEAL.HeuristicLib.Interop.TreeSearchLib;

public class StackedTreeSearchState<T, TS, TP, TM> : GenotypeAwareTreeSearchState<T, TS, TP, TM>,
                                                     IMutableState<StackedTreeSearchState<T, TS, TP, TM>, TM,
                                                         ObjectiveVectorQuality>
    where TP : class, IPartialSolutionProblem<T, TS>
    where TS : class, ISearchSpace<T>
    where TM : IMove<T>
{
    // backing field for Quality (cannot add setter to the override)
    private readonly ObjectiveVector? quality;
    private readonly ObjectiveVector bound;
    private readonly bool isTerminal;
    private readonly T candidate;

    public StackedTreeSearchState(T genotype, TreeSearchContext context) : base(context)
    {
        candidate = genotype;
        bound = BoundEvaluator.Evaluate([candidate], RandomNumberGenerator.NoRandom)[0];
        var t = isTerminal = Problem.IsTerminal(genotype, RandomNumberGenerator.NoRandom);
        if (!t)
            return;

        quality = Problem.Evaluate([genotype], RandomNumberGenerator.NoRandom)[0];
    }

    public StackedTreeSearchState(StackedTreeSearchState<T, TS, TP, TM> parent, TM move) : base(parent.Context)
    {
        var g = candidate = move.Apply(parent.Genotype);
        bound = MoveBoundEvaluator.ScoreMoves(parent.Genotype, parent.Bound, [move])[0];
        var t = isTerminal = Problem.IsTerminal(g, RandomNumberGenerator.NoRandom);
        if (!t)
            return;

        if (parent.Quality != null)
            quality = Evaluator.ScoreMoves(parent.Genotype, parent.Quality, [move])[0];
        else
            quality = Problem.Evaluate([g], RandomNumberGenerator.NoRandom)[0];
    }

    protected StackedTreeSearchState(StackedTreeSearchState<T, TS, TP, TM> other) : base(other)
    {
        candidate = other.Genotype;
        bound = other.Bound;
        isTerminal = other.IsTerminal;
        quality = other.quality;
    }

    protected override ObjectiveVector? Quality => quality;
    protected override ObjectiveVector Bound => bound;
    protected override bool IsTerminal => isTerminal;
    protected override T Genotype => candidate;

    protected override StackedTreeSearchState<T, TS, TP, TM> Copy() => new(this);

    protected override StackedTreeSearchState<T, TS, TP, TM> Branch(TM move) => new(this, move);

    protected override ObjectiveDirections Objective => Problem.Objective;
    public IEnumerable<TM> GetChoices() => Branches();

    public void Apply(TM choice) => throw new NotImplementedException();

    public void UndoLast() => throw new NotImplementedException();
}
