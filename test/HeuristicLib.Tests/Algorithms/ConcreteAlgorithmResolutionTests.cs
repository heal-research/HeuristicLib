using HEAL.HeuristicLib.Tests.TestSupport.Mocks;

namespace HEAL.HeuristicLib.Tests.Algorithms;

public sealed class ConcreteAlgorithmResolutionTests
{
    private static readonly IProblem<int, DummySearchSpace<int>> Problem =
        FuncProblem.Create(static (int candidate) => candidate, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    [Theory]
    [InlineData(nameof(HillClimber<int>))]
    [InlineData(nameof(GeneticAlgorithm<int>))]
    [InlineData(nameof(OffspringSelectionGeneticAlgorithm<int>))]
    [InlineData(nameof(EvolutionStrategy<int>))]
    [InlineData(nameof(NSGA2<int>))]
    [InlineData(nameof(GSEMO<int>))]
    [InlineData(nameof(RandomSearch<int>))]
    [InlineData(nameof(AlpsGeneticAlgorithm<int>))]
    [InlineData(nameof(IslandGeneticAlgorithm<int>))]
    public async Task EachScopeKeepsItsExecutorsAndAChildScopeObservesOnlyItsOwn(string kind)
    {
        var creatorPreparations = 0;
        var interceptorPreparations = 0;
        IOperator<Creation, int> creator = new CounterCreator(() => creatorPreparations++);
        var (algorithm, countInterceptions) = CreateAlgorithm(kind, creator, () => interceptorPreparations++);
        var parent = ResolutionScope.Create(TestContext.Current.CancellationToken);
        (await Next(parent, algorithm)).ShouldBe(1);

        var creations = new Counter();
        var interceptions = new Counter();
        var observing = algorithm.Substitute(creator.Invocations.Counting(creations), countInterceptions(interceptions));
        var child = parent.CreateChildScope();
        var observedCreations = parent.Results.Result(creations);
        var observedInterceptions = parent.Results.Result(interceptions);

        (await Next(child, observing)).ShouldBe(1);
        observedCreations.CurrentCount.ShouldBe(1);
        observedInterceptions.CurrentCount.ShouldBe(1);
        (await Next(parent, algorithm)).ShouldBe(2);
        observedCreations.CurrentCount.ShouldBe(1);
        observedInterceptions.CurrentCount.ShouldBe(1);
        (await Next(child, observing)).ShouldBe(2);
        observedCreations.CurrentCount.ShouldBe(2);
        observedInterceptions.CurrentCount.ShouldBe(2);
        creatorPreparations.ShouldBe(2);
        interceptorPreparations.ShouldBe(2);

        (await Next(ResolutionScope.Create(TestContext.Current.CancellationToken), algorithm)).ShouldBe(1);
        creatorPreparations.ShouldBe(3);
        interceptorPreparations.ShouldBe(3);
        observedCreations.CurrentCount.ShouldBe(2);
        observedInterceptions.CurrentCount.ShouldBe(2);
    }

    [Theory]
    [InlineData(nameof(HillClimber<int>))]
    [InlineData(nameof(GeneticAlgorithm<int>))]
    [InlineData(nameof(OffspringSelectionGeneticAlgorithm<int>))]
    [InlineData(nameof(EvolutionStrategy<int>))]
    [InlineData(nameof(NSGA2<int>))]
    [InlineData(nameof(GSEMO<int>))]
    [InlineData(nameof(AlpsGeneticAlgorithm<int>))]
    [InlineData(nameof(IslandGeneticAlgorithm<int>))]
    public async Task PausedIterator_KeepsItsInterceptorAndPreviousStateAcrossRebinding(string kind)
    {
        var creator = new CounterCreator(static () => { });
        var (algorithm, countInterceptions) = CreateAlgorithm(kind, creator, static () => { }, mutationRate: 1);
        var parent = ResolutionScope.Create(TestContext.Current.CancellationToken);
        await using var paused = Run(parent, algorithm).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await paused.MoveNextAsync()).ShouldBeTrue();
        Candidate(paused.Current).ShouldBe(1);

        var interceptions = new Counter();
        var child = parent.CreateChildScope();
        var observedInterceptions = parent.Results.Result(interceptions);
        await using var observed = Run(child, algorithm.Substitute(countInterceptions(interceptions))).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await observed.MoveNextAsync()).ShouldBeTrue();
        Candidate(observed.Current).ShouldBe(1);
        observedInterceptions.CurrentCount.ShouldBe(1);

        (await paused.MoveNextAsync()).ShouldBeTrue();
        Candidate(paused.Current).ShouldBe(0);
        observedInterceptions.CurrentCount.ShouldBe(1);
        (await observed.MoveNextAsync()).ShouldBeTrue();
        Candidate(observed.Current).ShouldBe(0);
        observedInterceptions.CurrentCount.ShouldBe(2);
    }

    // Each algorithm gets an interceptor over its own search state, together with a way to count that interceptor's calls.
    private static (IAlgorithm<int> Algorithm, Func<Counter, Substitution> CountInterceptions) CreateAlgorithm(string kind, IOperator<Creation, int> creator,
        Action prepareInterceptor, double mutationRate = 0.5)
    {
        if (kind == nameof(HillClimber<int>))
        {
            var solutionInterceptor = new IdentityInterceptor<SingleSolutionState<int>>(prepareInterceptor);
            var hillClimber = new HillClimber<int>
            {
                Creator = creator,
                Mutator = new ImprovingMutator(),
                Interceptor = solutionInterceptor,
                MaxNeighbors = 1,
                BatchSize = 1,
                Direction = LocalSearchDirection.FirstImprovement
            };
            return (hillClimber, counter => solutionInterceptor.Invocations.Counting(counter));
        }

        if (kind == nameof(RandomSearch<int>))
        {
            var solutionInterceptor = new IdentityInterceptor<SingleSolutionState<int>>(prepareInterceptor);
            var randomSearch = new RandomSearch<int> { Creator = creator, Interceptor = solutionInterceptor, MaximumCandidates = 1 };
            return (randomSearch, counter => solutionInterceptor.Invocations.Counting(counter));
        }

        if (kind == nameof(OffspringSelectionGeneticAlgorithm<int>))
        {
            var offspringSelectionInterceptor = new IdentityInterceptor<OffspringSelectionState<int>>(prepareInterceptor);
            var offspringSelection = new OffspringSelectionGeneticAlgorithm<int>
            {
                Creator = creator,
                Crossover = SelectFirstParentCrossover<int>.Instance,
                Mutator = new ImprovingMutator(),
                Interceptor = offspringSelectionInterceptor,
                PopulationSize = 1,
                OffspringBatchSize = 1,
                Elites = 0,
                MaximumGenerations = 3,
                MutationRate = mutationRate
            };
            return (offspringSelection, counter => offspringSelectionInterceptor.Invocations.Counting(counter));
        }

        if (kind == nameof(AlpsGeneticAlgorithm<int>))
        {
            var alpsInterceptor = new IdentityInterceptor<AlpsState<int>>(prepareInterceptor);
            var alps = new AlpsGeneticAlgorithm<int>
            {
                Creator = creator,
                Crossover = SelectFirstParentCrossover<int>.Instance,
                Mutator = new ImprovingMutator(),
                Interceptor = alpsInterceptor,
                Selector = new RandomSelector<AgedCandidate<int>>(),
                LayerSize = 1,
                Elites = 0,
                MaximumGenerations = 3,
                MutationRate = mutationRate
            };
            return (alps, counter => alpsInterceptor.Invocations.Counting(counter));
        }

        if (kind == nameof(IslandGeneticAlgorithm<int>))
        {
            var islandInterceptor = new IdentityInterceptor<IslandState<int>>(prepareInterceptor);
            var islands = new IslandGeneticAlgorithm<int>
            {
                Creator = creator,
                Crossover = SelectFirstParentCrossover<int>.Instance,
                Mutator = new ImprovingMutator(),
                Interceptor = islandInterceptor,
                NumberOfIslands = 1,
                IslandSize = 1,
                Elites = 0,
                MaximumGenerations = 3,
                MutationRate = mutationRate
            };
            return (islands, counter => islandInterceptor.Invocations.Counting(counter));
        }

        var interceptor = new IdentityInterceptor<PopulationState<int>>(prepareInterceptor);
        IAlgorithm<int> algorithm = kind switch
        {
            nameof(GeneticAlgorithm<int>) => new GeneticAlgorithm<int>
            {
                Creator = creator,
                Crossover = SelectFirstParentCrossover<int>.Instance,
                Mutator = new ImprovingMutator(),
                Interceptor = interceptor,
                Selector = new RandomSelector<int>(),
                PopulationSize = 1,
                Elites = 0,
                MaximumGenerations = 3,
                MutationRate = mutationRate
            },
            nameof(EvolutionStrategy<int>) => new EvolutionStrategy<int>
            {
                Creator = creator,
                Mutator = new ImprovingMutator(),
                Interceptor = interceptor,
                Selector = new RandomSelector<int>(),
                PopulationSize = 1,
                NumberOfOffspring = 1,
                MaximumGenerations = 3
            },
            nameof(NSGA2<int>) => new NSGA2<int>
            {
                Creator = creator,
                Crossover = SelectFirstParentCrossover<int>.Instance,
                Mutator = new ImprovingMutator(),
                Interceptor = interceptor,
                Selector = new RandomSelector<int>(),
                PopulationSize = 1,
                MaximumGenerations = 3,
                MutationRate = mutationRate
            },
            nameof(GSEMO<int>) => new GSEMO<int>
            {
                Creator = creator,
                Mutator = new ImprovingMutator(),
                Interceptor = interceptor,
                MaximumIterations = 3
            },
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return (algorithm, counter => interceptor.Invocations.Counting(counter));
    }

    private static IAsyncEnumerable<IPopulationState<int>> Run(ResolutionScope scope, IAlgorithm<int> algorithm)
    {
        return algorithm switch
        {
            HillClimber<int> or RandomSearch<int> => Run<SingleSolutionState<int>>(scope, algorithm),
            OffspringSelectionGeneticAlgorithm<int> => Run<OffspringSelectionState<int>>(scope, algorithm),
            AlpsGeneticAlgorithm<int> => Run<AlpsState<int>>(scope, algorithm),
            IslandGeneticAlgorithm<int> => Run<IslandState<int>>(scope, algorithm),
            _ => Run<PopulationState<int>>(scope, algorithm)
        };
    }

    private static IAsyncEnumerable<TState> Run<TState>(ResolutionScope scope, IAlgorithm<int> algorithm) where TState : class, ISearchState, IPopulationState<int>
    {
        return scope.Resolve<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, TState>(algorithm, Problem)
            .RunStreamingAsync(RandomNumberGenerator.Create(7), ct: TestContext.Current.CancellationToken);
    }

    private static async Task<int> Next(ResolutionScope scope, IAlgorithm<int> algorithm)
    {
        await using var iterator = Run(scope, algorithm).GetAsyncEnumerator(TestContext.Current.CancellationToken);
        (await iterator.MoveNextAsync()).ShouldBeTrue();
        return Candidate(iterator.Current);
    }

    private static int Candidate(IPopulationState<int> state) => state.Population.EvaluatedCandidates.Single().Candidate;

    private sealed record CounterCreator(Action Prepare) : Creator<int>
    {

        protected override ICreationExecutor<int> CreateExecutor<TRunSearchState>(ResolutionScope<int, ISearchSpace<int>, IProblem<int, ISearchSpace<int>>, TRunSearchState> scope)
        {
            Prepare();
            return new Executor();
        }

        private sealed class Executor
            : CreationExecutor<int>
        {
            private int invocations;

            public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) =>
            Enumerable.Repeat(++invocations, count).ToArray();
        }
    }

    private sealed record ImprovingMutator : SingleCandidateMutator<int>
    {
        public override int MutateCandidate(int parent, IRandomNumberGenerator random) => parent - 1;
    }

    private sealed record IdentityInterceptor<TSearchState>(Action Prepare) : Operator<Interception<TSearchState>, int>
        where TSearchState : class, ISearchState
    {
        // Counts private data construction for each executor.
        protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TRunSearchState>(ResolutionScope<int, TSearchSpace, TProblem, TRunSearchState> scope)
        {
            Prepare();
            return new Executor();
        }

        private sealed class Executor : InterceptionExecutor<TSearchState>
        {
            public override TSearchState Transform(TSearchState currentState, TSearchState? previousState, IRandomNumberGenerator random) => currentState;
        }

    }
}
