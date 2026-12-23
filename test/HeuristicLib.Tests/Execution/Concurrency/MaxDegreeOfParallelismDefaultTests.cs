using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.SpecialTestEncoding;

namespace HEAL.HeuristicLib.Tests.Execution.Concurrency;

public class MaxDegreeOfParallelismDefaultTests
{
    [Fact]
    public void SingleCandidateEvaluator_DefaultsToSequentialExecution()
    {
        var evaluator = new DummyEvaluator<SpecialGenotype, SpecialSearchSpace, SpecialProblem>();

        evaluator.MaxDegreeOfParallelism.ShouldBe(1);
    }

    [Fact]
    public void SingleSolutionProblem_DefaultsToSequentialExecution()
    {
        var problem = new SpecialProblem(0.0);

        problem.MaxDegreeOfParallelism.ShouldBe(1);
    }
}
