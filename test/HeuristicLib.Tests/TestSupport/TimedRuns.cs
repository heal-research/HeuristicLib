using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.TestSupport;

internal static class TimedRuns
{
    extension<TSearchState>(IAlgorithm<RealVector, TSearchState> algorithm) where TSearchState : class, ISearchState
    {
        public ExecutionStream<TSearchState> RunStreamingWithTime(TestFunctionProblem problem,
            IRandomNumberGenerator random, TimeProvider timeProvider, CancellationToken ct = default)
        {
            var run = new AlgorithmRun<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, TSearchState>(
                algorithm, problem, random, timeProvider);
            return run.Stream(cancellationToken: ct);
        }
    }
}
