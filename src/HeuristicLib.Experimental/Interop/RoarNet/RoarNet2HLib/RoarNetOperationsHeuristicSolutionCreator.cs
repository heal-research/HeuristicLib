using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Interop.RoarNet;

public sealed record RoarNetOperationsHeuristicSolutionCreator : StatelessCreator<Solution, RoarNetOperationsSearchSpace, RoarNetOperationsProblem>
{
    public override IReadOnlyList<Solution> Create(int count, IRandomNumberGenerator random, RoarNetOperationsSearchSpace operationsSearchSpace, RoarNetOperationsProblem operationsProblem) =>
        Enumerable.Range(0, count).Select(_ => operationsProblem.Operations.heuristic_solution(operationsProblem.RoarNetProblemInstance) ?? throw new NotSupportedException()).ToArray();
}
