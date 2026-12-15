using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Operators;

public class InterceptorConfigurationEqualityTests
{
    [Fact]
    public void WrappingInterceptor_ExposesConfiguredChildInterceptor()
    {
        var child = new OffsetInterceptor(1);

        new IdentityInterceptor(child).ChildOperator.ShouldBeSameAs(child);
    }

    private sealed record TestState(int Value) : SearchState;

    private sealed record OffsetInterceptor(int Offset)
        : StatelessInterceptor<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, TestState>
    {
        public override TestState Transform(TestState currentState, TestState? previousState, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, IProblem<int, DummySearchSpace<int>> problem) =>
            currentState with { Value = currentState.Value + Offset };
    }
    private sealed record IdentityInterceptor : WrappingOperator<Interception<TestState>, int>
    {
        public IdentityInterceptor(IOperator<Interception<TestState>, int> child) : base(child)
        {
        }

        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<int, TSearchSpace, TProblem, TSearchState> scope) => scope.ResolveOperator(ChildOperator);
    }

}
