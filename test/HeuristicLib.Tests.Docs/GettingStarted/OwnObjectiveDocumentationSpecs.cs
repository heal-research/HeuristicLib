#region getting-started-own-objective-imports
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
#endregion getting-started-own-objective-imports
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.GettingStarted;

public sealed class OwnObjectiveDocumentationSpecs
{
    [Fact]
    public void AFunctionBecomesAProblemWithoutANewClass()
    {
        #region getting-started-own-objective
        var space = new BoundedRealVectorSearchSpace(
            length: 2,
            minimum: [-5.0],
            maximum: [5.0]);

        var sphereProblem = FuncProblem.Create(
            evaluateFunc: (RealVector candidate) => candidate.Sum(x => x * x),
            encoding: space,
            objective: SingleObjective.Minimize);
        #endregion getting-started-own-objective

        sphereProblem.SearchSpace.ShouldBe(space);
        sphereProblem.Evaluate(new RealVector(3.0, 4.0), RandomNumberGenerator.Create(seed: 0), TestContext.Current.CancellationToken)[0].ShouldBe(25.0);
    }
}
