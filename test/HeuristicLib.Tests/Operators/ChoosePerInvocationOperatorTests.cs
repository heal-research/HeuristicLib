using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.ExecutionInfrastructure.OperatorFoundation;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators;

public class ChoosePerInvocationOperatorTests
{
    private static readonly FuncProblem<int, DummySearchSpace<int>> Problem =
        FuncProblem.Create((int x) => x, DummySearchSpace<int>.Instance, SingleObjective.Minimize);

    [Fact]
    public void SnapshotsChildrenAndWeightsWithStructuralEquality()
    {
        var first = new IndexMutator(0, _ => { });
        var second = new IndexMutator(1, _ => { });
        List<IOperator<Mutation, int>> children = [first, second];
        List<double> weights = [1.0, 2.0];

        var choice = ChoosePerInvocationOperator.Create(children, weights);
        children.Add(new IndexMutator(2, _ => { }));
        weights.Add(3.0);

        choice.ChildOperators.ShouldBe([first, second]);
        choice.Weights.ShouldBe([1.0, 2.0]);
        var equal = new ChoosePerInvocationOperator<Mutation, int>([first, second]) { Weights = [1.0, 2.0] };
        choice.ShouldBe(equal);
        choice.GetHashCode().ShouldBe(equal.GetHashCode());
        choice.ShouldNotBe(choice with { Weights = [2.0, 1.0] });

        var unweighted = ChoosePerInvocationOperator.Create(first, second);
        unweighted.Weights.ShouldBeEmpty();
        unweighted.ShouldNotBe(unweighted with { Weights = [0.5, 0.5] });
    }

    [Fact]
    public void ResolutionRejectsMissingChildrenAndMismatchedWeights()
    {
        var child = new IndexMutator(0, _ => { });
        var scope = CreateScope();

        Should.Throw<InvalidOperationException>(() => scope.Resolve(ChoosePerInvocationOperator.Create<Mutation, int>()));
        Should.Throw<InvalidOperationException>(() => scope.Resolve(ChoosePerInvocationOperator.Create(child) with { ChildOperators = [] }));
        Should.Throw<InvalidOperationException>(() => scope.Resolve(ChoosePerInvocationOperator.Create([child], [1.0, 1.0])));
        Should.Throw<InvalidOperationException>(() => scope.Resolve(ChoosePerInvocationOperator.Create([child, child], [1.0])));
    }

    // Uniform and weighted choices forward the same child and the next untouched draw to both roles.
    [Theory]
    [InlineData(new double[0], 0.5, 1)]
    [InlineData(new[] { 1.0, 2.0, 1.0 }, 0.0, 0)]
    [InlineData(new[] { 1.0, 2.0, 1.0 }, 0.25, 1)]
    [InlineData(new[] { 1.0, 2.0, 1.0 }, 0.75, 2)]
    [InlineData(new[] { double.PositiveInfinity, 1.0, double.PositiveInfinity }, 0.5, 2)]
    [InlineData(new[] { 0.0, double.NegativeInfinity, double.NaN }, 0.5, 1)]
    public void WholeCallChoiceMatchesAcrossOperationsAndPreservesDraws(double[] weights, double draw, int expected)
    {
        var mutations = new List<(int Index, double NextDraw)>();
        var selections = new List<(int Index, double NextDraw)>();
        var choice = ChoosePerInvocationOperator.Create(
            Enumerable.Range(0, 3).Select(index => (IOperator<Mutation, int>)new IndexMutator(index, mutations.Add)).ToArray(), weights);
        var selector = ChoosePerInvocationOperator.Create(
            Enumerable.Range(0, 3).Select(index => (IOperator<Selection, int>)new IndexSelector(index, selections.Add)).ToArray(), weights);
        IReadOnlyList<EvaluatedCandidate<int>> population = [EvaluatedCandidate.From(0, new ObjectiveVector(0.0))];

        CreateScope().Resolve(choice).Mutate([0], new SequenceRandomNumberGenerator(draw, 0.125));
        CreateScope().Resolve(selector).Select(population, 1, new SequenceRandomNumberGenerator(draw, 0.125));

        mutations.ShouldHaveSingleItem().ShouldBe((expected, 0.125));
        selections.ShouldHaveSingleItem().ShouldBe((expected, 0.125));
    }

    [Fact]
    public void TheChosenChildReceivesTheCallsArgumentsAndRandom()
    {
        var observed = new List<(IReadOnlyList<int> Parents, IRandomNumberGenerator Random, DummySearchSpace<int> SearchSpace, FuncProblem<int, DummySearchSpace<int>> Problem)>();
        var executor = CreateScope().Resolve(ChoosePerInvocationOperator.Create([new IndexMutator(0, _ => { }), new ObservingMutator(observed.Add)], [0.0, 1.0]));
        IReadOnlyList<int> parents = [1, 2];
        var random = RandomNumberGenerator.Create(3);

        executor.Mutate(parents, random).ShouldBeSameAs(parents);

        observed.ShouldHaveSingleItem().ShouldSatisfyAllConditions(
            call => call.Parents.ShouldBeSameAs(parents),
            call => call.Random.ShouldBeSameAs(random));
    }

    [Fact]
    public void ChoosesOneEvaluatorForTheWholeEvaluationCall()
    {
        var choice = ChoosePerInvocationOperator.Create([new ConstantEvaluator(10.0), new ConstantEvaluator(20.0)], [0.0, 1.0]);
        var executor = CreateScope().Resolve(choice);

        var objectives = executor.Evaluate([1, 2, 3], RandomNumberGenerator.Create(1));

        objectives.Select(objective => objective[0]).ShouldBe([20.0, 20.0, 20.0]);
    }

    [Fact]
    public void CountersCountTheChoiceOncePerCallAndOnlyTheChosenChild()
    {
        var first = new IndexMutator(0, _ => { });
        var second = new IndexMutator(1, _ => { });
        var choice = ChoosePerInvocationOperator.Create([first, second], [1.0, 0.0]);
        Counter firstCalls = new(), secondCalls = new(), choiceCalls = new(), choiceCandidates = new();
        var counted = choice
            .Substitute(ObservationSource.Create<Mutation, int, MutationObservation<int>>(first).Counting(firstCalls), ObservationSource.Create<Mutation, int, MutationObservation<int>>(second).Counting(secondCalls))
            .Counted(choiceCandidates, OperatorCountMetric.Candidates)
            .Counted(choiceCalls);
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var executor = scope
            .For<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(Problem).Resolve(counted);
        var random = RandomNumberGenerator.Create(1);

        for (var call = 0; call < 3; call++)
            executor.Mutate([1, 2], random);

        scope.Results.Result(firstCalls).CurrentCount.ShouldBe(3);
        scope.Results.Result(secondCalls).CurrentCount.ShouldBe(0);
        scope.Results.Result(choiceCalls).CurrentCount.ShouldBe(3);
        scope.Results.Result(choiceCandidates).CurrentCount.ShouldBe(6);
    }

    [Fact]
    public void EachConstructionResolvesItsChildrenInTheRequestingContext()
    {
        var child = new IndexMutator(0, _ => { });
        var choice = ChoosePerInvocationOperator.Create(child);
        var root = ResolutionScope.Create(TestContext.Current.CancellationToken);
        var plain = root.For<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(Problem).Resolve(choice);
        var countedScope = root.CreateChildScope();
        var counted = countedScope.For<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(Problem).Resolve(choice.Counting(child, out var calls));
        var random = RandomNumberGenerator.Create(1);

        plain.Mutate([1], random);
        counted.Mutate([1], random);

        root.Results.Result(calls).CurrentCount.ShouldBe(1);
    }

    [Fact]
    public void ChoosesAmongExternalOperationsWithoutAdapterChanges()
    {
        var choice = ChoosePerInvocationOperator.Create([new ChecksumValue(10), new ChecksumValue(20)], [0.0, 1.0]);
        var problem = new TestFunctionProblem(new SphereFunction(1));
        var executor = ResolutionScope.Create(TestContext.Current.CancellationToken).For<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>(problem).Resolve(choice);

        executor.Read(RandomNumberGenerator.Create(1)).ShouldBe(20);
    }

    private static ResolutionScope<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>> CreateScope() =>
        ResolutionScope.Create().For<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>(Problem);

    private sealed record IndexMutator(int Index, Action<(int Index, double NextDraw)> RecordInvocation) : StatelessMutator<int>
    {
        public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random)
        {
            RecordInvocation((Index, random.NextDouble()));
            return parents.Select(_ => Index).ToArray();
        }
    }

    private sealed record IndexSelector(int Index, Action<(int Index, double NextDraw)> RecordInvocation) : StatelessSelector<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random)
        {
            RecordInvocation((Index, random.NextDouble()));
            return population.Take(count).ToArray();
        }
    }

    private sealed record ObservingMutator(Action<(IReadOnlyList<int> Parents, IRandomNumberGenerator Random, DummySearchSpace<int> SearchSpace, FuncProblem<int, DummySearchSpace<int>> Problem)> RecordInvocation)
        : StatelessMutator<int, DummySearchSpace<int>, FuncProblem<int, DummySearchSpace<int>>>
    {
        public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random, DummySearchSpace<int> searchSpace, FuncProblem<int, DummySearchSpace<int>> problem)
        {
            RecordInvocation((parents, random, searchSpace, problem));
            return parents;
        }
    }

    private sealed record ConstantEvaluator(double Value) : StatelessEvaluator<int>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<int> candidates, IRandomNumberGenerator random) =>
            candidates.Select(_ => new ObjectiveVector(Value)).ToArray();
    }

    private sealed record ChecksumValue(int Value) : IOperator<Checksum, RealVector>
    {
        IExecutor IOperator<RealVector>.CreateExecutor<TSearchSpace, TProblem, TSearchState>(
            ResolutionScope<RealVector, TSearchSpace, TProblem, TSearchState> scope) => new Executor(Value);

        private sealed class Executor(int value) : IChecksumExecutor
        {
            public int Read(IRandomNumberGenerator random) => value;
        }
    }
}
