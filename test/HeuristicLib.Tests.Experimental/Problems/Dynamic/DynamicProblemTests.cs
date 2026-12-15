using HEAL.HeuristicLib.Problems.Dynamic;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Problems.Dynamic;

public class DynamicProblemTests
{
    [Fact]
    public void CancelingTheToken_EndsARunningEvaluationAndLeavesTheProblemUsable()
    {
        using var cancellation = new CancellationTokenSource();
        using var problem = new CancelableProblem(cancellation.Cancel);

        Should.Throw<OperationCanceledException>(() => problem.Evaluate([1], RandomNumberGenerator.Create(42), cancellation.Token));

        // An update waits for the evaluations in flight, so it only succeeds once the canceled one has ended.
        problem.UpdateOnce();
        problem.CurrentEpoch.ShouldBe(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public void AnInvalidMaxDegreeOfParallelism_IsRejectedWhenTheProblemIsCreated(int maxDegreeOfParallelism)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new CancelableProblem(() => { }) { MaxDegreeOfParallelism = maxDegreeOfParallelism })
            .ActualValue.ShouldBe(maxDegreeOfParallelism);
    }

    private sealed class CancelableProblem(Action evaluating) : DynamicProblem<CancelableProblem, int, UnrestrictedSearchSpace<int>>(
        SingleObjective.Minimize, UnrestrictedSearchSpace<int>.Instance, RandomNumberGenerator.Create(0), new EvaluationCountSchedule(10))
    {
        protected override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, int epoch) => throw new InvalidOperationException("The batch did not pass its token.");

        protected override ObjectiveVector Evaluate(int candidate, IRandomNumberGenerator random, int epoch, CancellationToken cancellationToken)
        {
            evaluating();
            cancellationToken.ThrowIfCancellationRequested();
            return candidate;
        }

        protected override void Update() { }
    }
}
