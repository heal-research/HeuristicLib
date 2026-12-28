using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Runs;

internal static class RunSessionTestSupport
{
    // A session that never reaches the status a test waits for fails the test instead of hanging the suite.
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(60);

    public static RunSession<AlgorithmRun<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>>>
        CreateSession(SteppingAlgorithm algorithm, PopulationState<int>? initialState = null)
    {
        return RunSession.Create(token => CreateRun(algorithm, token), initialState);
    }

    public static AlgorithmRun<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>> CreateRun(
        SteppingAlgorithm algorithm, CancellationToken cancellationToken)
    {
        return algorithm.CreateRun(
            MetaAlgorithmTestHelpers.CreateIntegerProblem(), RandomNumberGenerator.Create(42), cancellationToken: cancellationToken);
    }

    // Zero before the first state. The states of a SteppingAlgorithm count up from 1.
    public static int Step(PopulationState<int>? state) => state is null ? 0 : MetaAlgorithmTestHelpers.StateCandidate(state);

    extension(RunSession session)
    {
        public async Task<RunStatus> WaitUntilAsync(Func<RunStatus, bool> condition)
        {
            var cancellationToken = TestContext.Current.CancellationToken;
            return await session.Follow(cancellationToken)
                .FirstAsync(condition, cancellationToken)
                .AsTask()
                .WaitAsync(Limit, cancellationToken);
        }

        public Task<RunStatus> WaitForEndAsync() => session.WaitUntilAsync(static status => status.HasEnded);

        public Task<RunStatus> WaitForPauseAsync() => session.WaitUntilAsync(static status => status.State == RunLifecycleState.Paused);
    }
}
