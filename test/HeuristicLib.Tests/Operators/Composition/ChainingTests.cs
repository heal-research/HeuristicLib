using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

public sealed class ChainingTests
{
    [Fact]
    public void Then_RunsMutatorsInOrder()
    {
        PipelineOperator<Mutation, RealVector> pipeline = new Add(1).Then(new Halve().AsMutator(), new Add(3));

        Mutate(pipeline, 1, 5).ShouldBe([4, 6]);
    }

    [Fact]
    public void Then_RunsRefinersInOrder()
    {
        PipelineOperator<Refinement, RealVector> pipeline = new Clamp().Then(new Halve());

        Refine(pipeline, 100, 2).ShouldBe([2.56, 1]);
    }

    [Fact]
    public void AsIterated_RepeatsAMutator()
    {
        Mutate(new Add(1).AsIterated(3), 0).ShouldBe([3]);
        Mutate(new Add(1).AsIterated(0), 0).ShouldBe([0]);
        Mutate(new Add(1).AsIterated(-1), 0).ShouldBe([0]);
    }

    [Fact]
    public void AsIterated_NeedsNoMemoryPerIterationAndStopsOnCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        var scope = ResolutionScope.Create(cancellation.Token)
            .For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, PopulationState<RealVector>>(Problem);
        var mutator = scope.Resolve(new Add(1).AsIterated(int.MaxValue));
        cancellation.Cancel();

        Should.Throw<OperationCanceledException>(() => mutator.Mutate(Vectors(0), Rng()));
    }

    [Fact]
    public void EveryStep_DrawsFromItsOwnStream()
    {
        var random = Rng();
        var noise = Scope().Resolve(new Noise());
        var expected = noise.Mutate(noise.Mutate(Vectors(0, 1), random.Fork(0)), random.Fork(1)).Numbers();

        Mutate(new Noise().Then(new Noise()), 0, 1).ShouldBe(expected);
        Mutate(new Noise().AsIterated(2), 0, 1).ShouldBe(expected);
    }

    [Fact]
    public void AnInterceptor_IsChainedAndRepeated()
    {
        var population = Population.From(Members(1, 2, 3, 4)).ToPopulationState();
        var drop = new DropFirst();

        Scope().Resolve(drop.Then(drop)).Transform(population, null, Rng()).Population.EvaluatedCandidates.Numbers().ShouldBe([3, 4]);
        Scope().Resolve(drop.AsIterated(3)).Transform(population, null, Rng()).Population.EvaluatedCandidates.Numbers().ShouldBe([4]);
    }

    [Fact]
    public void AnOperationFromAnotherAssembly_GetsEveryGenericComposition()
    {
        var increment = new Increment();
        IOperator<Counting, RealVector> composed = increment.Then(increment).AsIterated(3)
            .CycleWith(increment)
            .AppliedWhen(Trigger.EveryNthIteration(2), otherwise: PipelineOperator.Create<Counting, RealVector>());
        var executor = (ICountingExecutor)Scope().ResolveOperator(composed);

        new[] { executor.Count(0), executor.Count(0), executor.Count(0), executor.Count(0) }.ShouldBe([0, 6, 0, 1]);
    }

    private sealed record DropFirst : StatelessInterceptor<RealVector, PopulationState<RealVector>>
    {
        public override PopulationState<RealVector> Transform(PopulationState<RealVector> currentState, PopulationState<RealVector>? previousState, IRandomNumberGenerator random) =>
            Population.From(currentState.Population.EvaluatedCandidates.Skip(1)).ToPopulationState();
    }

    private interface ICountingExecutor : IOperatorExecutor
    {
        int Count(int value);
    }

    private sealed record Increment : Operator<Counting, RealVector>
    {
        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<RealVector, TSearchSpace, TProblem, TSearchState> scope) => new Executor();

        private sealed class Executor : ICountingExecutor
        {
            public int Count(int value) => value + 1;
        }
    }

    private sealed class Counting : IChainableOperation<Counting>
    {
        static bool IOperation<Counting>.IsExecutor<TCandidate, TSearchState>(IExecutor executor) => executor is ICountingExecutor;

        static IExecutor IOperation<Counting>.Wrap<TCandidate, TSearchState, TWrapper>(IExecutor executor, TWrapper wrapper) => new Wrapped<TWrapper>(executor, wrapper);

        static IExecutor IChainableOperation<Counting>.Chain<TCandidate, TSearchState>(IReadOnlyList<IExecutor> steps, CancellationToken cancellationToken) => new Chained(steps, cancellationToken);

        private sealed class Chained(IReadOnlyList<IExecutor> steps, CancellationToken cancellationToken) : ChainingExecutor<ICountingExecutor>(steps, cancellationToken), ICountingExecutor
        {
            public int Count(int value) => Run(value, Rng(), static (step, current, _) => step.Count(current));
        }

        private readonly struct Invocation(ICountingExecutor executor, int value) : IInvocation<int>
        {
            private readonly ICountingExecutor executor = executor;

            public IRandomNumberGenerator Random => CompositionFixture.Rng();

            public int Proceed(IExecutor? executor = null, IRandomNumberGenerator? random = null) => ((ICountingExecutor?)executor ?? this.executor).Count(value);
        }

        private sealed class Wrapped<TWrapper>(IExecutor executor, TWrapper wrapper) : WrappingExecutor<ICountingExecutor, TWrapper>(executor, wrapper), ICountingExecutor
            where TWrapper : struct, IInvocationWrapper
        {
            public int Count(int value) => Wrapper.Invoke<Invocation, int>(new(Executor, value));
        }
    }
}
