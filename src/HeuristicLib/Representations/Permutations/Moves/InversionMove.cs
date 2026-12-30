namespace HEAL.HeuristicLib.Permutations;

/// <summary>Reverses the inclusive segment from <paramref name="Start"/> to <paramref name="End"/>.</summary>
public readonly record struct InversionMove(int Start, int End) : IMove<Permutation>
{
    public Permutation Apply(Permutation candidate) => candidate.Reverse(Start, End);
}
