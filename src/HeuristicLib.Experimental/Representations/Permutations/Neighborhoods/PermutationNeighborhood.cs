using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Permutations;

public abstract record PermutationNeighborhood<TMove> : Neighborhood<Permutation, PermutationSearchSpace, IProblem<Permutation, PermutationSearchSpace>, TMove>;
