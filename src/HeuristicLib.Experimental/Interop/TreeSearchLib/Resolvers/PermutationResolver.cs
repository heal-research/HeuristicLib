using HEAL.HeuristicLib.Permutations;

namespace HEAL.HeuristicLib.Interop.TreeSearchLib;

public readonly struct PermutationResolver : IDecisionResolver<Permutation, int>
{
    public Permutation Resolve(IEnumerable<int> choices) => new(choices);
}
