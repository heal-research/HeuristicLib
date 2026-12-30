using HEAL.HeuristicLib.PartialProblems;

namespace HEAL.HeuristicLib.Interop.TreeSearchLib;

public class CandidateTreeSearchState<T, TS, TP, TM> : GenotypeAwareTreeSearchState<T, TS, TP, TM>
    where TP : class, IPartialSolutionProblem<T, TS>
    where TS : class, ISearchSpace<T>
    where TM : IMove<T>
{
    public CandidateTreeSearchState(T genotype, TreeSearchContext context) : base(context)
    {
        Genotype = genotype;
        Bound = BoundEvaluator.Evaluate([genotype], RandomNumberGenerator.NoRandom)[0];
        var t = IsTerminal = Problem.IsTerminal(genotype, RandomNumberGenerator.NoRandom);
        if (!t)
            return;

        Quality = Problem.Evaluate([genotype], RandomNumberGenerator.NoRandom)[0];
    }

    public CandidateTreeSearchState(CandidateTreeSearchState<T, TS, TP, TM> parent, TM move) : base(parent.Context)
    {
        var g = Genotype = move.Apply(parent.Genotype);
        Bound = MoveBoundEvaluator.ScoreMoves(parent.Genotype, parent.Bound, [move])[0];
        var t = IsTerminal = Problem.IsTerminal(g, RandomNumberGenerator.NoRandom);
        if (!t)
            return;

        if (parent.Quality != null)
            Quality = Evaluator.ScoreMoves(parent.Genotype, parent.Quality, [move])[0];
        else
            Quality = Problem.Evaluate([g], RandomNumberGenerator.NoRandom)[0];
    }

    protected CandidateTreeSearchState(CandidateTreeSearchState<T, TS, TP, TM> other) : base(other)
    {
        Genotype = other.Genotype;
        Bound = other.Bound;
        IsTerminal = other.IsTerminal;
        Quality = other.Quality;
    }

    protected override ObjectiveVector? Quality { get; }
    protected override ObjectiveVector Bound { get; }
    protected override bool IsTerminal { get; }
    protected override T Genotype { get; }

    protected override CandidateTreeSearchState<T, TS, TP, TM> Copy() => new(this);

    protected override CandidateTreeSearchState<T, TS, TP, TM> Branch(TM move) => new(this, move);

    protected override ObjectiveDirections Objective => Problem.Objective;
}
