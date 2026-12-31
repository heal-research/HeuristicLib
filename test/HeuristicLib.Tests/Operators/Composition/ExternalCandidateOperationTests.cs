using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

public sealed class ExternalCandidateOperationTests
{
    [Fact]
    public void AnOperationFromAnotherAssembly_GetsEveryCompositionForCandidates()
    {
        var addTen = new Shift(10);
        var subtractOne = new Shift(-1);
        var outside = new OutsideSearchSpaceCondition<RealVector>();

        Run(addTen.TransformWith(new Add(1)), 0, 1).ShouldBe([11, 12]);
        Run(addTen.TransformWith(new Halve()), 0, 2).ShouldBe([5, 6]);
        Run(subtractOne.AppliedIf(outside, otherwise: addTen), 8, 0).ShouldBe([7, 10]);
        Run(subtractOne.AppliedIf(outside, otherwise: addTen.TransformWith(new Add(1))), 8, 0).ShouldBe([7, 11]);
        Run(subtractOne.AppliedIf(outside), 8, 0).ShouldBe([7, 0]);
        Run(subtractOne.AppliedWhen(Trigger.EveryNthIteration(2)), 3).ShouldBe([3]);
        Run(subtractOne.AppliedAtRate(0), 3).ShouldBe([3]);
        Run(subtractOne.Then(addTen), 3).ShouldBe([12]);
        Run(subtractOne.CheckedForImprovement(), 3, 0).ShouldBe([2, 0]);
        Run(subtractOne.CycleWith(new Shift(-3)).BestOf(2), 3).ShouldBe([0]);
    }

    private static double[] Run(IOperator<Shifting, RealVector> shifter, params double[] values)
    {
        var executor = (IShiftingExecutor<RealVector>)Scope().ResolveOperator(shifter);
        return executor.Shift(Vectors(values), Rng()).Numbers();
    }

    private interface IShiftingExecutor<TCandidate> : IOperatorExecutor
    {
        IReadOnlyList<TCandidate> Shift(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random);
    }

    private sealed record Shift(double Amount) : Operator<Shifting, RealVector>
    {
        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<RealVector, TSearchSpace, TProblem, TSearchState> scope) => new Executor(Amount);

        private sealed class Executor(double amount) : IShiftingExecutor<RealVector>
        {
            public IReadOnlyList<RealVector> Shift(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random) =>
                [.. candidates.Select(candidate => new RealVector(candidate[0] + amount))];
        }
    }

    private sealed class Shifting : ICandidateOperation<Shifting>, ICandidateInputOperation<Shifting>, IChainableOperation<Shifting>
    {
        static bool IOperation<Shifting>.IsExecutor<TCandidate, TSearchState>(IExecutor executor) => executor is IShiftingExecutor<TCandidate>;

        static IExecutor IOperation<Shifting>.Wrap<TCandidate, TSearchState, TWrapper>(IExecutor executor, TWrapper wrapper) => new Wrapped<TCandidate, TWrapper>(executor, wrapper);

        static IExecutor IItemOperation<Shifting>.Route<TCandidate, TSearchState>(WeightedRouter<IExecutor> children) => new Routed<TCandidate>(children);

        static IExecutor ICandidateInputOperation<Shifting>.WrapCandidates<TCandidate, TSearchState, TWrapper>(IExecutor executor, TWrapper wrapper) =>
            new CandidateWrapped<TCandidate, TWrapper>(executor, wrapper);

        static IExecutor IChainableOperation<Shifting>.Chain<TCandidate, TSearchState>(IReadOnlyList<IExecutor> steps, CancellationToken cancellationToken) =>
            new Chained<TCandidate>(steps, cancellationToken);

        private readonly struct Invocation<TCandidate>(IShiftingExecutor<TCandidate> executor, IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random)
            : IInvocation<IReadOnlyList<TCandidate>>, ICandidateInvocation<TCandidate, TCandidate>
        {
            private readonly IShiftingExecutor<TCandidate> executor = executor;
            private readonly IRandomNumberGenerator random = random;

            public IReadOnlyList<TCandidate> Candidates { get; } = candidates;

            public IRandomNumberGenerator Random => random;

            public IReadOnlyList<TCandidate> Proceed(IExecutor? executor = null, IRandomNumberGenerator? random = null) =>
                ((IShiftingExecutor<TCandidate>?)executor ?? this.executor).Shift(Candidates, random ?? this.random);

            public IReadOnlyList<TCandidate> Proceed(IReadOnlyList<TCandidate>? candidates = null, IExecutor? executor = null, IRandomNumberGenerator? random = null) =>
                ((IShiftingExecutor<TCandidate>?)executor ?? this.executor).Shift(candidates ?? Candidates, random ?? this.random);
        }

        private sealed class Wrapped<TCandidate, TWrapper>(IExecutor executor, TWrapper wrapper)
            : WrappingExecutor<IShiftingExecutor<TCandidate>, TWrapper>(executor, wrapper), IShiftingExecutor<TCandidate>
            where TWrapper : struct, IInvocationWrapper
        {
            public IReadOnlyList<TCandidate> Shift(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
                Wrapper.Invoke<Invocation<TCandidate>, IReadOnlyList<TCandidate>>(new(Executor, candidates, random));
        }

        private sealed class Routed<TCandidate>(WeightedRouter<IExecutor> children) : RoutingExecutor<IShiftingExecutor<TCandidate>>(children), IShiftingExecutor<TCandidate>
        {
            public IReadOnlyList<TCandidate> Shift(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
                Children.Route(candidates, random, static (child, batch, batchRandom) => child.Shift(batch, batchRandom));
        }

        private sealed class Chained<TCandidate>(IReadOnlyList<IExecutor> steps, CancellationToken cancellationToken)
            : ChainingExecutor<IShiftingExecutor<TCandidate>>(steps, cancellationToken), IShiftingExecutor<TCandidate>
        {
            public IReadOnlyList<TCandidate> Shift(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
                Run(candidates, random, static (step, batch, stepRandom) => step.Shift(batch, stepRandom));
        }

        private sealed class CandidateWrapped<TCandidate, TWrapper>(IExecutor executor, TWrapper wrapper)
            : WrappingExecutor<IShiftingExecutor<TCandidate>, TWrapper>(executor, wrapper), IShiftingExecutor<TCandidate>
            where TWrapper : struct, ICandidateInvocationWrapper<TCandidate>
        {
            public IReadOnlyList<TCandidate> Shift(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random) =>
                Wrapper.Invoke<Invocation<TCandidate>, TCandidate>(new(Executor, candidates, random));
        }
    }
}
