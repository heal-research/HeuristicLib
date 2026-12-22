using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Operators.Terminators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using HEAL.HeuristicLib.Tests.TestSupport.Random;

namespace HEAL.HeuristicLib.Tests.Operators;

/// <summary>An operator that makes several child calls gives each of them its own random stream.</summary>
public sealed class OperatorRandomStreamTests
{
    private static readonly IOperator<Mutation, int> Mutator = new NoChangeMutator<int>();
    private static readonly IOperator<Crossover, int> Crossover = SelectFirstParentCrossover<int>.Instance;
    private static readonly IOperator<Refinement, int> Refiner = NoChangeRefiner<int>.Instance;
    private static readonly IOperator<Evaluation, int> Evaluator = new ProblemEvaluator<int>();
    private static readonly IOperator<Selection, int> Selector = new RandomSelector<int>();
    private static readonly IOperator<Termination, int> Terminator = new NeverTerminator<int>();
    private static readonly IOperator<Interception<PopulationState<int>>, int> Interceptor = new IdentityInterceptor<int, PopulationState<int>>();

    private static readonly int[] Candidates = [1, 2, 3, 4, 5, 6, 7, 8];
    private static readonly Parents<int>[] ParentPairs = [.. Candidates.Select(candidate => Parents.From(candidate, candidate))];

    // Every member has the same objective vector, so a distinct-pairs selector uses all its attempts.
    private static readonly EvaluatedCandidate<int>[] Members = [.. Candidates.Select(candidate => EvaluatedCandidate.From(candidate, new ObjectiveVector(0.0)))];

    private static readonly Dictionary<string, (int Calls, Action<StreamRecorder, ResolutionScope<int, DummySearchSpace<int>, IProblem<int, DummySearchSpace<int>>, PopulationState<int>>, IRandomNumberGenerator> Call)> Compositions = new()
    {
        ["TransformedCreator"] = (2, (recorder, scope, random) => scope.Resolve(TransformedCreator.Create(recorder.Record(new OneCreator()), recorder.Record(Mutator))).Create(8, random)),
        ["TransformedCrossover"] = (2, (recorder, scope, random) => scope.Resolve(TransformedCrossover.Create(recorder.Record(Crossover), recorder.Record(Mutator))).Cross(ParentPairs, random)),
        ["PipelineMutator"] = (2, (recorder, scope, random) => scope.Resolve(PipelineMutator.Create(recorder.Record(Mutator), recorder.Record(Mutator))).Mutate(Candidates, random)),
        ["PipelineRefiner"] = (2, (recorder, scope, random) => scope.Resolve(PipelineRefiner.Create(recorder.Record(Refiner), recorder.Record(Refiner))).Refine(Candidates, random)),
        ["IteratedRefiner"] = (3, (recorder, scope, random) => scope.Resolve(IteratedRefiner.Create(recorder.Record(Refiner), 3)).Refine(Candidates, random)),
        ["ImprovementCheckingRefiner"] = (3, (recorder, scope, random) => scope.Resolve(recorder.Record(Refiner).CheckedForImprovement(recorder.Record(Evaluator))).Refine(Candidates, random)),
        ["RefinementEvaluator"] = (2, (recorder, scope, random) => scope.Resolve(RefinementEvaluator.Create(recorder.Record(Refiner), recorder.Record(Evaluator))).Evaluate(Candidates, random)),
        ["RepeatingEvaluator"] = (3, (recorder, scope, random) => scope.Resolve(new RepeatingEvaluator<int>(recorder.Record(Evaluator), 3)).Evaluate(Candidates, random)),
        ["GenderSpecificSelector"] = (2, (recorder, scope, random) => scope.Resolve(GenderSpecificSelector.Create(recorder.Record(Selector), recorder.Record(Selector))).Select(Members, 8, random)),
        ["DistinctParentPairsSelector"] = (3, (recorder, scope, random) => scope.Resolve(new DistinctParentPairsSelector<int>(recorder.Record(Selector), 3)).Select(Members, 8, random)),
        ["AnyTerminator"] = (2, (recorder, scope, random) => scope.Resolve(AnyTerminator.Create(recorder.Record(Terminator), recorder.Record(Terminator))).IsTerminalState(State, random)),
        ["AllTerminator"] = (2, (recorder, scope, random) => scope.Resolve(AllTerminator.Create(recorder.Record(new AlwaysTerminator()), recorder.Record(Terminator))).IsTerminalState(State, random)),
        ["PipelineInterceptor"] = (2, (recorder, scope, random) => scope.Resolve(PipelineInterceptor.Create(recorder.Record(Interceptor), recorder.Record(Interceptor))).Transform(State, null, random)),
        ["ChoosePerItemOperator creation"] = (2, (recorder, scope, random) => scope.Resolve(ChoosePerItemOperator.Create(recorder.Record(new OneCreator()), recorder.Record(new OneCreator()))).Create(8, random)),
        ["ChoosePerItemOperator crossover"] = (2, (recorder, scope, random) => scope.Resolve(ChoosePerItemOperator.Create(recorder.Record(Crossover), recorder.Record(Crossover))).Cross(ParentPairs, random)),
        ["ChoosePerItemOperator mutation"] = (2, (recorder, scope, random) => scope.Resolve(ChoosePerItemOperator.Create(recorder.Record(Mutator), recorder.Record(Mutator))).Mutate(Candidates, random)),
        ["ChoosePerItemOperator refinement"] = (2, (recorder, scope, random) => scope.Resolve(ChoosePerItemOperator.Create(recorder.Record(Refiner), recorder.Record(Refiner))).Refine(Candidates, random)),
        ["ChoosePerItemOperator evaluation"] = (2, (recorder, scope, random) => scope.Resolve(ChoosePerItemOperator.Create(recorder.Record(Evaluator), recorder.Record(Evaluator))).Evaluate(Candidates, random)),
        ["Retry"] = (3, (recorder, scope, random) => scope.Resolve(recorder.Record(new FailingMutator(failures: 2)).Retry(3)).Mutate(Candidates, random))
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
