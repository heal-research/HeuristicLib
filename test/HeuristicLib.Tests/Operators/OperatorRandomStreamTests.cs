using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators;

/// <summary>An operator that makes several child calls gives each of them its own random stream.</summary>
public sealed class OperatorRandomStreamTests
{
    private static readonly IOperator<Mutation, int> Mutator = new NoChangeOperator<Mutation, int>();
    private static readonly IOperator<Crossover, int> Crossover = SelectFirstParentCrossover<int>.Instance;
    private static readonly IOperator<Refinement, int> Refiner = NoChangeOperator<Refinement, int>.Instance;
    private static readonly IOperator<Evaluation, int> Evaluator = new ProblemEvaluator<int>();
    private static readonly IOperator<Selection, int> Selector = new RandomSelector<int>();
    private static readonly IOperator<Termination, int> Terminator = new NeverTerminator<int>();
    private static readonly IOperator<Interception<PopulationState<int>>, int> Interceptor = new NoChangeOperator<Interception<PopulationState<int>>, int>();

    private static readonly int[] Candidates = [1, 2, 3, 4, 5, 6, 7, 8];
    private static readonly Parents<int>[] ParentPairs = [.. Candidates.Select(candidate => Parents.From(candidate, candidate))];

    // Every member has the same objective vector, so a distinct-pairs selector uses all its attempts.
    private static readonly EvaluatedCandidate<int>[] Members = [.. Candidates.Select(candidate => EvaluatedCandidate.From(candidate, new ObjectiveVector(0.0)))];

    // Add calls, unlike indexers, fail on a duplicate name.
    private static readonly Dictionary<string, (int Calls, Action<StreamRecorder, ResolutionScope<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>>, IRandomNumberGenerator> Call)> Compositions = new()
    {
        { "MutatedCreator", (2, (recorder, scope, random) => scope.Resolve(MutatedOperator.Create(recorder.Record(new OneCreator()), recorder.Record(Mutator))).Create(8, random)) },
        { "MutatedCrossover", (2, (recorder, scope, random) => scope.Resolve(MutatedOperator.Create(recorder.Record(Crossover), recorder.Record(Mutator))).Cross(ParentPairs, random)) },
        { "PipelineOperator mutation", (2, (recorder, scope, random) => scope.Resolve(PipelineOperator.Create(recorder.Record(Mutator), recorder.Record(Mutator))).Mutate(Candidates, random)) },
        { "PipelineOperator refinement", (2, (recorder, scope, random) => scope.Resolve(PipelineOperator.Create(recorder.Record(Refiner), recorder.Record(Refiner))).Refine(Candidates, random)) },
        { "RefinedOperator", (2, (recorder, scope, random) => scope.Resolve(RefinedOperator.Create(recorder.Record(Mutator), recorder.Record(Refiner))).Mutate(Candidates, random)) },
        { "ConditionalOperator", (2, (recorder, scope, random) => scope.Resolve(recorder.Record(Mutator).AppliedIf(new EvenCondition(), otherwise: recorder.Record(Mutator))).Mutate(Candidates, random)) },
        { "BestOfOperator", (4, (recorder, scope, random) => scope.Resolve(recorder.Record(Mutator).BestOf(2, recorder.Record(Evaluator))).Mutate(Candidates, random)) },
        { "ImprovementCheckingMutator", (3, (recorder, scope, random) => scope.Resolve(recorder.Record(Mutator).CheckedForImprovement(recorder.Record(Evaluator))).Mutate(Candidates, random)) },
        { "IteratedOperator", (3, (recorder, scope, random) => scope.Resolve(IteratedOperator.Create(recorder.Record(Refiner), 3)).Refine(Candidates, random)) },
        { "ImprovementCheckingRefiner", (3, (recorder, scope, random) => scope.Resolve(recorder.Record(Refiner).CheckedForImprovement(recorder.Record(Evaluator))).Refine(Candidates, random)) },
        { "RefinementEvaluator", (2, (recorder, scope, random) => scope.Resolve(RefinementEvaluator.Create(recorder.Record(Refiner), recorder.Record(Evaluator))).Evaluate(Candidates, random)) },
        { "RepeatingEvaluator", (3, (recorder, scope, random) => scope.Resolve(new RepeatingEvaluator<int>(recorder.Record(Evaluator), 3)).Evaluate(Candidates, random)) },
        { "GenderSpecificSelector", (2, (recorder, scope, random) => scope.Resolve(GenderSpecificSelector.Create(recorder.Record(Selector), recorder.Record(Selector))).Select(Members, 8, random)) },
        { "DistinctParentPairsSelector", (3, (recorder, scope, random) => scope.Resolve(new DistinctParentPairsSelector<int>(recorder.Record(Selector), 3)).Select(Members, 8, random)) },
        { "AnyTerminator", (2, (recorder, scope, random) => scope.Resolve(AnyTerminator.Create(recorder.Record(Terminator), recorder.Record(Terminator))).IsTerminalState(State, random)) },
        { "AllTerminator", (2, (recorder, scope, random) => scope.Resolve(AllTerminator.Create(recorder.Record(new AlwaysTerminator()), recorder.Record(Terminator))).IsTerminalState(State, random)) },
        { "PipelineOperator interception", (2, (recorder, scope, random) => scope.Resolve(PipelineOperator.Create(recorder.Record(Interceptor), recorder.Record(Interceptor))).Transform(State, null, random)) },
        { "ChoosePerItemOperator creation", (2, (recorder, scope, random) => scope.Resolve(ChoosePerItemOperator.Create(recorder.Record(new OneCreator()), recorder.Record(new OneCreator()))).Create(8, random)) },
        { "ChoosePerItemOperator crossover", (2, (recorder, scope, random) => scope.Resolve(ChoosePerItemOperator.Create(recorder.Record(Crossover), recorder.Record(Crossover))).Cross(ParentPairs, random)) },
        { "ChoosePerItemOperator mutation", (2, (recorder, scope, random) => scope.Resolve(ChoosePerItemOperator.Create(recorder.Record(Mutator), recorder.Record(Mutator))).Mutate(Candidates, random)) },
        { "ChoosePerItemOperator refinement", (2, (recorder, scope, random) => scope.Resolve(ChoosePerItemOperator.Create(recorder.Record(Refiner), recorder.Record(Refiner))).Refine(Candidates, random)) },
        { "ChoosePerItemOperator evaluation", (2, (recorder, scope, random) => scope.Resolve(ChoosePerItemOperator.Create(recorder.Record(Evaluator), recorder.Record(Evaluator))).Evaluate(Candidates, random)) },
        { "Retry", (3, (recorder, scope, random) => scope.Resolve(recorder.Record(new FailingMutator(failures: 2)).Retry(3)).Mutate(Candidates, random)) }
    };

    private static PopulationState<int> State => Population.From(Members).ToPopulationState();

    public static TheoryData<string> Names => [.. Compositions.Keys];

    [Theory]
    [MemberData(nameof(Names))]
    public void Composition_GivesEveryChildCallItsOwnStream(string name)
    {
        var recorder = new StreamRecorder();
        var scope = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>>(MetaAlgorithmTestHelpers.CreateIntegerProblem());

        Compositions[name].Call(recorder, scope, RandomNumberGenerator.Create(42));

        recorder.ShouldHaveSeparateStreams(Compositions[name].Calls);
    }

    private sealed record EvenCondition : ICandidateCondition<int>
    {
        public bool Holds(int candidate, IProblem<int, ISearchSpace<int>> problem) => candidate % 2 == 0;
    }

    private sealed record OneCreator : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) => Enumerable.Repeat(1, count).ToArray();
    }

    private sealed record AlwaysTerminator : StatelessTerminator<int>
    {
        public override bool IsTerminalState() => true;
    }

    private sealed record FailingMutator : StatelessMutator<int>
    {
        private int remainingFailures;

        public FailingMutator(int failures)
        {
            remainingFailures = failures;
        }

        public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random) =>
            remainingFailures-- > 0 ? throw new RetryableOperationException("again") : parents;
    }
}
