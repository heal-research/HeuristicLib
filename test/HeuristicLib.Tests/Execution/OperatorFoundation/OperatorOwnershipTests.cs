using System.Runtime.CompilerServices;
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.ExecutionInfrastructure.OperatorFoundation;

public sealed class OperatorOwnershipTests
{
    private static readonly TestFunctionProblem Problem = new(new SphereFunction(1));
    private static readonly RealVector[] Input = [new(2.0)];

    private static ResolutionScope<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem> Typed(ResolutionScope scope) =>
        scope.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(Problem);

    private static double Invoke(IMutationExecutor<RealVector> executor) =>
        executor.Mutate(Input, RandomNumberGenerator.Create(7))[0][0];

    [Fact]
    public void NamedConfigurations_ResolveToTheChildExecutor()
    {
        var typed = Typed(ResolutionScope.Create());
        IOperator<Mutation, RealVector> mutation = new IdentityMutation();
        var named = mutation.Named("inner").Named("outer");

        typed.Resolve(named).ShouldBeSameAs(typed.Resolve(mutation));
    }

    [Fact]
    public void NamedConfiguration_HasItsOwnSelectableName()
    {
        IOperator<Mutation, RealVector> mutation = new IdentityMutation();
        var named = mutation.Named("inner").Named("outer");

        named.ShouldBeAssignableTo<INamedConfiguration>().Name.ShouldBe("outer");
        named.ShouldNotBeSameAs(mutation);
    }

    [Fact]
    public void NamedConfiguration_SharesTheChildsPrivateStateWithinTheScope()
    {
        var typed = Typed(ResolutionScope.Create());
        IOperator<Mutation, RealVector> counting = new CountingMutation();

        Invoke(typed.Resolve(counting)).ShouldBe(1.0);
        Invoke(typed.Resolve(counting.Named("count"))).ShouldBe(2.0);
    }

    [Fact]
    public void StatelessMutation_ThroughANameReturnsItsDomainResult()
    {
        var typed = Typed(ResolutionScope.Create());
        IOperator<Mutation, RealVector> mutation = new IdentityMutation();

        var executor = typed.Resolve(mutation.Named("inner").Named("outer"));

        executor.Mutate(Input, RandomNumberGenerator.Create(1)).ShouldBeSameAs(Input);
    }

    [Fact]
    public void StatelessEvaluation_ReturnsTheObjectiveVectorFromTheDomainMethod()
    {
        var typed = Typed(ResolutionScope.Create());
        IOperator<Evaluation, RealVector> evaluation = new SphereEvaluation();

        var result = typed.Resolve(evaluation).Evaluate(Input, RandomNumberGenerator.Create(1));

        result.ShouldHaveSingleItem()[0].ShouldBe(4.0);
    }

    [Fact]
    public void ResolveOptional_ReturnsNullForAnAbsentOperator()
    {
        var typed = Typed(ResolutionScope.Create());
        IOperator<Mutation, RealVector>? absent = null;

        typed.ResolveOptional(absent).ShouldBeNull();
    }

    [Fact]
    public void TryResolve_InfersTheExecutorAndReturnsNoRejectionOnSuccess()
    {
        var typed = Typed(ResolutionScope.Create());
        IOperator<Mutation, RealVector> mutation = new IdentityMutation();

        var succeeded = typed.TryResolve(mutation, out var resolved, out var reason);

        succeeded.ShouldBeTrue();
        resolved.ShouldBeSameAs(typed.Resolve(mutation));
        reason.ShouldBeNull();
    }

    [Fact]
    public void ConsumerDefinedOperation_ResolvesThroughAGenericTopologyAndName()
    {
        var typed = Typed(ResolutionScope.Create());
        IOperator<Checksum, RealVector> checksum = new SharedOperations(new ProbeLog());
        var configured = new Forward<Checksum, RealVector>(checksum).Named("external");

        typed.Resolve(configured).Read(RandomNumberGenerator.Create(1)).ShouldBe(3);
    }

    [Fact]
    public void ConsumerDefinedOperation_RecommendationReturnsFreshConfigurations()
    {
        var recommendation = new ChecksumRecommendation();

        recommendation.TryCreateRecommendedOperator(out var first).ShouldBeTrue();
        recommendation.TryCreateRecommendedOperator(out var second).ShouldBeTrue();
        first.ShouldNotBeNull().ShouldNotBeSameAs(second.ShouldNotBeNull());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DifferentOperationsAndCompatibleStateViews_ShareOneExecutor(bool evaluationFirst)
    {
        var log = new ProbeLog();
        var source = new SharedOperations(log);
        var root = ResolutionScope.Create();
        var typed = Typed(root);
        IOperator<Mutation, RealVector> mutation = source;
        IOperator<Evaluation, RealVector> evaluation = source;
        if (evaluationFirst)
            _ = typed.Resolve(evaluation);
        var operation = typed.Resolve(mutation);
        var control = operation.ShouldBeAssignableTo<ILiveValue>();
        control.Value.ShouldBe(3);

        control.Value = 12;
        _ = typed.Resolve(evaluation);
        var named = typed.Resolve(mutation.Named("one").Named("two"));
        var stateView = root.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, ProbeState>(Problem);

        Invoke(operation).ShouldBe(12.0);
        typed.Resolve((IOperator<Checksum, RealVector>)source).Read(RandomNumberGenerator.Create(1)).ShouldBe(12);
        Invoke(named).ShouldBe(12.0);
        stateView.Resolve(mutation).ShouldBeSameAs(operation);
        typed.Resolve(mutation).ShouldBeSameAs(operation);
        log.Preparations.ShouldBe(1);
        log.Constructions.ShouldBe(1);
    }

    [Fact]
    public void IndependentRoots_CreateIndependentExecutorState()
    {
        var log = new ProbeLog();
        IOperator<Mutation, RealVector> source = new SharedOperations(log);
        var first = Typed(ResolutionScope.Create()).Resolve(source);
        first.ShouldBeAssignableTo<ILiveValue>().Value = 12;

        var second = Typed(ResolutionScope.Create()).Resolve(source);

        Invoke(first).ShouldBe(12.0);
        Invoke(second).ShouldBe(3.0);
        log.Preparations.ShouldBe(2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TerminationViews_ShareTheExecutorBuiltFirst(bool narrowFirst)
    {
        var source = new SharedOperations(new ProbeLog());
        IOperator<Termination, RealVector> termination = source;
        var scope = ResolutionScope.Create();
        var broad = scope.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, ISearchState>(Problem);
        var narrow = scope.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, ProbeState>(Problem);
        if (narrowFirst)
            _ = narrow.Resolve(termination.Named("narrow"));
        _ = broad.Resolve(termination.Named("broad"));
        _ = narrow.Resolve(termination.Named("narrow"));

        source.Log.Preparations.ShouldBe(1);
        narrow.Resolve(termination).IsTerminalState(new ProbeState(), RandomNumberGenerator.Create(0)).ShouldBeFalse();
    }

    [Fact]
    public void InterceptionViews_ResolveTheStateNamedByTheOperation()
    {
        var interceptor = new IdentityInterceptor(new ProbeLog());
        var root = ResolutionScope.Create();
        var exact = root.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, ProbeState>(Problem);
        var broadState = root.For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, ISearchState>(Problem);
        var state = new ProbeState();

        broadState.Resolve(interceptor).Transform(state, null, RandomNumberGenerator.Create(1)).ShouldBeSameAs(state);
        exact.Resolve(interceptor).Transform(state, null, RandomNumberGenerator.Create(1)).ShouldBeSameAs(state);
        interceptor.Log.Preparations.ShouldBe(1);
        interceptor.Log.Constructions.ShouldBe(1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChildAndParentScopes_BuildIndependentPrivateState(bool childFirst)
    {
        IOperator<Mutation, RealVector> source = new CountingMutation();
        var parent = ResolutionScope.Create();
        var child = parent.CreateChildScope();
        if (!childFirst)
            _ = Typed(parent).Resolve(source);

        var local = Typed(child).Resolve(source);
        var ancestor = Typed(parent).Resolve(source);

        Invoke(local).ShouldBe(1.0);
        Invoke(ancestor).ShouldBe(1.0);
        Invoke(Typed(child).Resolve(source)).ShouldBe(2.0);
    }

    [Fact]
    public void EqualConfigurations_UseIndependentExecutorsWithinOneScope()
    {
        var typed = Typed(ResolutionScope.Create());
        IOperator<Mutation, RealVector> source = new CountingMutation();
        IOperator<Mutation, RealVector> equalCopy = new CountingMutation();

        source.ShouldBe(equalCopy);
        Invoke(typed.Resolve(source)).ShouldBe(1.0);
        Invoke(typed.Resolve(equalCopy)).ShouldBe(1.0);
    }

    [Fact]
    public void SiblingScopes_BuildIndependentPrivateState()
    {
        IOperator<Mutation, RealVector> source = new CountingMutation();
        var root = ResolutionScope.Create();
        var left = root.CreateChildScope();
        var right = root.CreateChildScope();

        Invoke(Typed(left).Resolve(source)).ShouldBe(1.0);
        Invoke(Typed(right).Resolve(source)).ShouldBe(1.0);
        Invoke(Typed(root.CreateChildScope()).Resolve(source)).ShouldBe(1.0);
    }

    [Fact]
    public void RebindingInAChildScope_KeepsTheEarlierExecutorsChild()
    {
        IOperator<Mutation, RealVector> child = new NodeTokenMutation(new ProbeLog());
        IOperator<Mutation, RealVector> source = new ContextualMutation(child);
        var root = ResolutionScope.Create();
        var first = Typed(root).Resolve(source);

        var second = Typed(root.CreateChildScope()).Resolve(source);

        first.ShouldNotBeSameAs(second);
        Invoke(first).ShouldBe(1.0);
        Invoke(second).ShouldBe(2.0);
        Invoke(first).ShouldBe(1.0);
    }

    [Fact]
    public void CompositeResolvedInAChildScope_UsesTheScopesExistingChildExecutor()
    {
        IOperator<Mutation, RealVector> counter = new CountingMutation();
        var parent = ResolutionScope.Create();
        var localScope = parent.CreateChildScope();
        var local = Typed(localScope).Resolve(counter);
        var parentComposite = new ContextualMutation(counter);

        var parentNode = Typed(parent).Resolve(parentComposite);
        var descendantNode = Typed(localScope).Resolve(parentComposite);

        Invoke(local).ShouldBe(1.0);
        Invoke(parentNode).ShouldBe(1.0);
        Invoke(descendantNode).ShouldBe(2.0);
    }

    [Fact]
    public void PreparationFailure_RejectsFurtherResolutionInTheSameScope()
    {
        var log = new ProbeLog { FailPreparation = true };
        IOperator<Mutation, RealVector> mutation = new SharedOperations(log);
        var typed = Typed(ResolutionScope.Create());

        Should.Throw<InvalidOperationException>(() => typed.Resolve(mutation)).Message.ShouldContain("preparation failure");
        Should.Throw<InvalidOperationException>(() => typed.Resolve(mutation)).Message.ShouldContain("Resolve through a new scope");
        log.Preparations.ShouldBe(1);
    }

    [Theory]
    [InlineData(true, "preparation failure")]
    [InlineData(false, "construction failure")]
    public void NewRoot_CanResolveAfterAnEarlierRootFailed(bool failPreparation, string failure)
    {
        var log = new ProbeLog { FailPreparation = failPreparation, FailConstruction = !failPreparation };
        IOperator<Mutation, RealVector> mutation = new SharedOperations(log);
        var failed = Typed(ResolutionScope.Create());
        Should.Throw<InvalidOperationException>(() => failed.Resolve(mutation)).Message.ShouldContain(failure);
        log.Preparations.ShouldBe(1);

        log.FailPreparation = false;
        log.FailConstruction = false;
        var recovered = Typed(ResolutionScope.Create()).Resolve(mutation);

        Invoke(recovered).ShouldBe(3.0);
        log.Preparations.ShouldBe(2);
    }

    [Fact]
    public void RecursiveConstruction_IsRejectedWhenTheOperationChanges()
    {
        var source = new CyclicOperations();
        var typed = Typed(ResolutionScope.Create());

        Should.Throw<InvalidOperationException>(() => typed.Resolve((IOperator<Mutation, RealVector>)source))
            .Message.ShouldContain("Recursive construction");
        source.Preparations.ShouldBe(1);
    }

    [Fact]
    public void RecursiveConstruction_IsRejectedAcrossOperatorAndConfigurationNode()
    {
        var mixed = new MixedCycle();
        var typed = Typed(ResolutionScope.Create());

        Should.Throw<InvalidOperationException>(() => typed.Resolve(mixed)).Message.ShouldContain("Recursive construction");
    }

    [Fact]
    public void EachScope_ConstructsPrivateStateForAConsumerDefinedRole()
    {
        var ownRole = new OwnRoleNode();
        var scope = ResolutionScope.Create();
        var first = scope.Resolve(ownRole);

        var second = scope.CreateChildScope().Resolve(ownRole);

        first.ShouldNotBeSameAs(second);
        first.State.ShouldNotBeSameAs(second.State);
        first.State.ShouldNotBeSameAs(scope.CreateChildScope().Resolve(ownRole).State);
        first.State.ShouldNotBeSameAs(ResolutionScope.Create().Resolve(ownRole).State);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference Source, WeakReference Executor) MakeDiscarded(ResolutionScope root)
    {
        IOperator<Mutation, RealVector> source = new CountingMutation();
        var executor = Typed(root.CreateChildScope()).Resolve(source);
        return (new WeakReference(source), new WeakReference(executor));
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference MakeFreshExecutor(ResolutionScope root, IOperator<Mutation, RealVector> source) =>
        new(Typed(root.CreateChildScope()).Resolve(source));

    [Fact]
    public void LiveRootAndSource_DoNotRetainDiscardedChildExecutors()
    {
        var root = ResolutionScope.Create();
        IOperator<Mutation, RealVector> retainedSource = new CountingMutation();
        var discarded = MakeDiscarded(root);
        var discardedExecutor = MakeFreshExecutor(root, retainedSource);
        for (var attempt = 0; attempt < 5 && (discarded.Source.IsAlive || discarded.Executor.IsAlive || discardedExecutor.IsAlive); attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        discarded.Source.IsAlive.ShouldBeFalse();
        discarded.Executor.IsAlive.ShouldBeFalse();
        discardedExecutor.IsAlive.ShouldBeFalse();
        GC.KeepAlive(root);
        GC.KeepAlive(retainedSource);
    }

    private sealed class Node(object? state = null) : IExecutor
    {
        public object? State { get; } = state;
    }

    private sealed class OwnRoleNode : IConfigurationNode<Node>
    {
        public Node CreateExecutionNode(ResolutionScope scope) => new(new object());
    }

    private sealed class CyclicOperations : IOperator<Mutation, RealVector>, IOperator<Evaluation, RealVector>
    {
        public int Preparations { get; private set; }
        // One public method implements every operation's CreateExecutor, whose signature does not name the operation.
        public IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(ResolutionScope<RealVector, TSearchSpace, TProblem, TSearchState> scope)
            where TSearchSpace : class, ISearchSpace<RealVector>
            where TProblem : class, IProblem<RealVector, TSearchSpace>
            where TSearchState : class, ISearchState
        {
            Preparations++;
            _ = Typed(scope).Resolve((IOperator<Evaluation, RealVector>)this);
            throw new InvalidOperationException("Cycle was not detected.");
        }
    }

    private sealed class MixedCycle : IOperator<Mutation, RealVector>
    {
        IExecutor IOperator<RealVector>.CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<RealVector, TSearchSpace, TProblem, TSearchState> scope)
        {
            _ = scope.Resolve(new Bridge(this));
            throw new InvalidOperationException("Mixed cycle was not detected.");
        }

        private sealed class Bridge(IOperator<Mutation, RealVector> child) : IConfigurationNode<Node>
        {
            public Node CreateExecutionNode(ResolutionScope scope)
            {
                _ = Typed(scope).Resolve(child);
                return new Node();
            }
        }
    }
}
