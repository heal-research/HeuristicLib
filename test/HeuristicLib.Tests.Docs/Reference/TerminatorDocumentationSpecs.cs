using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.Reference;

public sealed class TerminatorDocumentationSpecs
{
    [Theory]
    [InlineData(1, 100, true)]
    [InlineData(100, 1, true)]
    [InlineData(2, 2, false)]
    public void OneTargetPerObjectiveStopsWhenAnyObjectiveReachesItsValue(double first, double second, bool expected)
    {
        var problem = new MultiObjectiveTestFunctionProblem(new Zdt1(dimension: 2));

        #region any-objective-target
        var anyObjective = TargetTerminator.For(problem, new ObjectiveVector(1, double.PositiveInfinity))
            .Or(TargetTerminator.For(problem, new ObjectiveVector(double.PositiveInfinity, 1)));
        #endregion any-objective-target

        var state = Population.From([EvaluatedCandidate.From<RealVector>([0.0, 0.0], new ObjectiveVector(first, second))]).ToPopulationState();
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken)
            .Resolve<RealVector, BoundedRealVectorSearchSpace, MultiObjectiveTestFunctionProblem, PopulationState<RealVector>>(anyObjective, problem);

        executor.IsTerminalState(state, RandomNumberGenerator.Create(seed: 1)).ShouldBe(expected);
    }
}
