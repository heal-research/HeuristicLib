using HEAL.HeuristicLib.Permutations;

namespace HEAL.HeuristicLib.DynamicProblems;

public sealed class ActivatedTravelingSalesmanExactBestKnownProvider(ITravelingSalesmanExactSolver exactSolver)
    : IBestKnownObjectiveProvider<Permutation, PermutationSearchSpace, ActivatedTravelingSalesmanProblem>
{
    public ObjectiveVector GetBestKnown(ActivatedTravelingSalesmanProblem problem) => exactSolver.Solve(problem).Quality;
}
