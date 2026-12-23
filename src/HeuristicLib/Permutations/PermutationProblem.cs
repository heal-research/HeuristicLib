using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Permutations;

public abstract class PermutationProblem<TSelf>(ObjectiveDirections objective, PermutationSearchSpace searchSpace) :
  SingleSolutionProblem<TSelf, Permutation, PermutationSearchSpace>(objective, searchSpace)
    where TSelf : PermutationProblem<TSelf>;
