using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Interop.RoarNet;

public sealed record RoarNetOperationsRandomSolutionCreator : StatelessCreator<Solution, RoarNetOperationsSearchSpace, RoarNetOperationsProblem>
{
    public override IReadOnlyList<Solution> Create(int count, IRandomNumberGenerator random, RoarNetOperationsSearchSpace operationsSearchSpace, RoarNetOperationsProblem operationsProblem) =>
        Enumerable.Range(0, count).Select(_ => operationsProblem.Operations.random_solution(operationsProblem.RoarNetProblemInstance)).ToArray();
}
