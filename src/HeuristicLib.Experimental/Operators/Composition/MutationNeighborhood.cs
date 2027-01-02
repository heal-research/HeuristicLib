using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Composition;

public partial record MutationNeighborhood<TG, TS, TP>([property: Parameter] StatelessMutator<TG, TS, TP> Mutator) : Neighborhood<TG, TS, TP, int>
    where TS : class, ISearchSpace<TG>
    where TP : class, IProblem<TG, TS>
{
    public override TG Apply(TG candidate, int move, IRandomNumberGenerator random, TS searchSpace, TP problem) =>
        Mutator.Mutate([candidate], random.Fork(move), searchSpace, problem)[0];

#pragma warning disable S2190
    public override IEnumerable<int> Moves(TG candidate, IRandomNumberGenerator random, TS searchSpace, TP problem)
#pragma warning restore S2190
    {
        while (true)
        {
            yield return random.NextInt(int.MaxValue, inclusiveHigh: true);
        }
    }
}
