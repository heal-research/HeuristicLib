using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems.Partial;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;
using TreesearchLib;

namespace HEAL.HeuristicLib.APIs.TreeSearchLib.SearchStates;

public class StackedTreeSearchState<T, TS, TP, TM> : GenotypeAwareTreeSearchState<T, TS, TP, TM>,
                                                     IMutableState<StackedTreeSearchState<T, TS, TP, TM>, TM,
                                                         ObjectiveVectorQuality>
    where TP : class, IPartialSolutionProblem<T, TS>
    where TS : class, ISearchSpace<T>
{
    // backing field for Quality (cannot add setter to the override)
    private readonly ObjectiveVector? quality;
    private readonly ObjectiveVector bound;
    private readonly bool isTerminal;
    private readonly T candidate;

    public StackedTreeSearchState(T genotype, TreeSearchContext context) : base(context)
    {
        candidate = genotype;
        bound = BoundsEvaluator.Evaluate(candidate, RandomNumberGenerator.NoRandom);
        var t = isTerminal = Problem.IsTerminal(genotype, RandomNumberGenerator.NoRandom);
        if (!t)
            return;

        quality = Problem.Evaluate([genotype], RandomNumberGenerator.NoRandom)[0];
    }

    public StackedTreeSearchState(StackedTreeSearchState<T, TS, TP, TM> parent, TM move) : base(parent.Context)
    {
        var g = candidate = Applier.Apply(parent.Genotype, move, RandomNumberGenerator.NoRandom);
        bound = BoundsEvaluator.Evaluate(parent.Bound, parent.Genotype, move, RandomNumberGenerator.NoRandom);
        var t = isTerminal = Problem.IsTerminal(g, RandomNumberGenerator.NoRandom);
        if (!t)
            return;

        if (parent.Quality != null)
            quality = Evaluator.Evaluate(parent.Quality, parent.Genotype, move, RandomNumberGenerator.NoRandom);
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

    protected override IEnumerable<TM> Branches() =>
        Creator.Moves(Genotype, RandomNumberGenerator.NoRandom);

    protected override StackedTreeSearchState<T, TS, TP, TM> Branch(TM move) => new(this, move);

    protected override ObjectiveDirections Objective => Problem.Objective;
    public IEnumerable<TM> GetChoices() => Branches();

    public void Apply(TM choice) => throw new NotImplementedException();

    public void UndoLast() => throw new NotImplementedException();
}
