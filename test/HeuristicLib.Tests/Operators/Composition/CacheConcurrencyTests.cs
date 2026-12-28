using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Composition.Operators;

public sealed class CacheConcurrencyTests
{
    [Fact]
    public async Task ConcurrentCacheMissesEvaluateOutsideTheSharedStoreAndPublishSafely()
    {
        using var overlap = new Barrier(2);
        var source = new OverlappingEvaluator(overlap).Cached();
        var root = ResolutionScope.Create(TestContext.Current.CancellationToken);
        root.Share(source);
        var problem = new TestFunctionProblem(new SphereFunction(1));
        var scope = root.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(problem);
        var first = scope.Resolve(source);
        var second = scope.CreateChildScope().Resolve(source);
        var candidate = new RealVector(2.0);
        var results = await Task.WhenAll(
            OnItsOwnThread(() => first.Evaluate([candidate], RandomNumberGenerator.Create(1))),
            OnItsOwnThread(() => second.Evaluate([candidate], RandomNumberGenerator.Create(2))));
        results.Select(result => result[0][0]).ShouldBe([4.0, 4.0]);
        // No third participant reaches the barrier: this call must be a cache hit.
        first.Evaluate([candidate], RandomNumberGenerator.Create(3))[0][0].ShouldBe(4.0);
    }

    // Both evaluations block until the other one runs. On a busy pool the second could wait in the first one's queue.
    private static Task<T> OnItsOwnThread<T>(Func<T> evaluate) =>
        Task.Factory.StartNew(evaluate, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    private sealed record OverlappingEvaluator(Barrier Gate) : Evaluator<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
    {
        protected override IEvaluationExecutor<RealVector> CreateExecutor<TRunSearchState>(ResolutionScope<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, TRunSearchState> scope) => new Executor(Gate);

        private sealed class Executor(Barrier gate) : EvaluationExecutor<RealVector>
        {
            public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random)
            {
                if (!gate.SignalAndWait(TimeSpan.FromSeconds(10)))
                    throw new InvalidOperationException("Concurrent evaluations did not overlap.");
                return candidates.Select(candidate => new ObjectiveVector(candidate[0] * candidate[0])).ToArray();
            }

            public override IReadOnlyList<ObjectiveVector>? TryScore(
                Neighbors<RealVector> neighbors, ObjectiveVector quality, IRandomNumberGenerator random)
            {
                return null;
            }

            public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
                IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random)
            {
                return Evaluate(candidates, random);
            }
        }
    }
}
