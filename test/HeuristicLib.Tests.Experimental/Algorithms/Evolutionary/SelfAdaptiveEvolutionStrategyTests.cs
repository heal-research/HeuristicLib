using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Experimental.Evolutionary;

public class SelfAdaptiveEvolutionStrategyTests
{
    [Fact]
    public void PlusSelectionKeepsTheReevaluatedParentWithItsOriginalStepSizes()
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));
        var algorithm = EvolutionStrategy.SelfAdaptive(initialStepSize: 0.5, populationSize: 1, numberOfOffspring: 1,
            strategy: EvolutionStrategyType.Plus, maximumGenerations: 1, reevaluation: Trigger.EveryIteration());
        var parent = new SelfAdaptiveCandidate<RealVector, RealVector>(
            RealVector.Create(new double[3]), RealVector.Create(0.1, 0.2, 0.3));
        // The origin must beat the mutated child once its stale score is replaced.
        var initial = Population.From([parent.ToEvaluated(new ObjectiveVector(double.PositiveInfinity))]).ToPopulationState();

        var result = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(1), initialState: initial, cancellationToken: TestContext.Current.CancellationToken);

        var survivor = result.Population.EvaluatedCandidates.ShouldHaveSingleItem();
        survivor.Candidate.ShouldBe(parent);
        survivor.ObjectiveVector[0].ShouldBe(0);
        initial.Population.EvaluatedCandidates[0].ObjectiveVector[0].ShouldBe(double.PositiveInfinity);
    }

    [Fact]
    public void SelfAdaptive_IsACommaStrategyOverCandidatesWithAStepSizePerPosition()
    {
        var algorithm = EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0);

        var strategy = algorithm.Algorithm.ShouldBeOfType<EvolutionStrategy<SelfAdaptiveCandidate<RealVector, RealVector>>>();
        strategy.Strategy.ShouldBe(EvolutionStrategyType.Comma);
        strategy.PopulationSize.ShouldBe(15);
        strategy.NumberOfOffspring.ShouldBe(100);
        strategy.Mutator.ShouldBeOfType<LogNormalSelfAdaptiveMutator>();
        algorithm.Decoder.ShouldBe(StepSizeSelfAdaptation.ForVectors(stepSizePerPosition: true));
    }

    [Fact]
    public void SelfAdaptive_TakesTheChildrenAsAMultipleOfThePopulation()
    {
        var algorithm = EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0, populationSize: 4, numberOfOffspring: 1.5, maximumGenerations: 2);
        var batches = new List<int>();
        var evaluator = ((EvolutionStrategy<SelfAdaptiveCandidate<RealVector, RealVector>>)algorithm.Algorithm).Evaluator;

        Run(algorithm.Substitute(evaluator.Invocations.Observing(call => batches.Add(call.Candidates.Count))), seed: 1);

        batches.ShouldBe([4, 6]);
    }

    [Fact]
    public void SelfAdaptive_IsValidForARealVectorProblem_UnlessTheInitialStepSizeIsNotPositive()
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));

        EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0).Validate(problem).IsValid.ShouldBeTrue();
        EvolutionStrategy.SelfAdaptive(initialStepSize: 0.0).Validate(problem).IsValid.ShouldBeFalse();
    }

    // The run evaluates the candidates of the problem, which it decodes from the self-adaptive ones, so analyzers of both
    // observe it. With an evaluator that decreases the objective value by one, they show that it evaluated them.
    [Fact]
    public void SelfAdaptive_EvaluatesTheProblemsCandidatesWithTheGivenEvaluator()
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));
        var points = Analyzer.BestSoFar<RealVector>();
        var candidates = Analyzer.BestSoFar<SelfAdaptiveCandidate<RealVector, RealVector>>();

        var run = EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0, maximumGenerations: 5, evaluator: new ShiftedSphere())
            .CreateRun(problem, RandomNumberGenerator.Create(1), [points, candidates], cancellationToken: TestContext.Current.CancellationToken);
        var state = run.Complete();

        run.Result(points).Count.ShouldBeGreaterThan(0);
        run.Result(candidates).Count.ShouldBe(run.Result(points).Count);
        state.Population.EvaluatedCandidates.ShouldAllBe(candidate => Math.Abs(candidate.ObjectiveVector[0] - (candidate.Candidate.ObjectParameters.Sum(x => x * x) - 1)) < 1e-12);
    }

    [Fact]
    public void SelfAdaptive_SearchesRandomKeysOfAPermutationProblem()
    {
        var problem = FuncProblem.Create((Permutation order) => order.Select((element, position) => Math.Abs(element - position)).Sum(), new PermutationSearchSpace(5), SingleObjective.Minimize);
        var strategy = EvolutionStrategy.SelfAdaptive(initialStepSize: 0.3, maximumGenerations: 10);
        var keys = problem.DecodedBy(RandomKeys.Instance);

        var decodedProblem = strategy.RunToCompletion(keys, RandomNumberGenerator.Create(5), cancellationToken: TestContext.Current.CancellationToken);
        var decodedAlgorithm = strategy.Decoded(RandomKeys.Instance).RunToCompletion(problem, RandomNumberGenerator.Create(5), cancellationToken: TestContext.Current.CancellationToken);

        // The identity is the only permutation without displacement.
        BestQuality(decodedProblem).ShouldBe(0);
        decodedAlgorithm.Population.EvaluatedCandidates.ShouldBe(decodedProblem.Population.EvaluatedCandidates);
    }

    // The scales of the positions differ by up to 1000. One shared step size has to fit the steepest position, so the
    // others hardly move, while a step size per position fits each of them.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SelfAdaptive_OnDifferentlyScaledPositions_NeedsAStepSizePerPosition(int seed)
    {
        var perPosition = Run(EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0, maximumGenerations: 100), seed);
        var shared = Run(EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0, stepSizePerPosition: false, maximumGenerations: 100), seed);

        BestQuality(perPosition).ShouldBeLessThan(1e-9);
        BestQuality(shared).ShouldBeGreaterThan(1e-3);
    }

    // The optimal step size of a position is inversely proportional to its scale, so the flattest position, which is 1000
    // times flatter than the steepest, keeps far larger step sizes.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SelfAdaptive_LearnsLargerStepSizesForFlatterPositions(int seed)
    {
        var state = Run(EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0, maximumGenerations: 50), seed);

        (MeanLogStepSize(state, position: 0) - MeanLogStepSize(state, position: 3)).ShouldBeGreaterThan(Math.Log(10));
    }

    // The initial step size is only a start: selection grows one that is far too small and shrinks one as wide as the
    // search space. Step sizes many times wider clamp every child to a corner, which leaves selection nothing to choose.
    [Theory]
    [InlineData(1e-6)]
    [InlineData(10)]
    public void SelfAdaptive_RecoversFromAnUnsuitableInitialStepSize(double initialStepSize)
    {
        var state = Run(EvolutionStrategy.SelfAdaptive(initialStepSize, maximumGenerations: 200), seed: 1);

        BestQuality(state).ShouldBeLessThan(1e-9);
    }

    private sealed record ShiftedSphere : StatelessEvaluator<RealVector>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random)
        {
            return [.. candidates.Select(candidate => new ObjectiveVector(candidate.Sum(x => x * x) - 1))];
        }
    }

    private static PopulationState<SelfAdaptiveCandidate<RealVector, RealVector>> Run(IAlgorithm<RealVector, PopulationState<SelfAdaptiveCandidate<RealVector, RealVector>>> algorithm, int seed)
    {
        double[] scales = [1, 10, 100, 1000];
        var problem = FuncProblem.Create(
            (RealVector point) => point.Select((value, position) => Math.Pow(scales[position] * (value - 1), 2)).Sum(),
            new BoundedRealVectorSearchSpace(4, -5, 5),
            SingleObjective.Minimize);
        return algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(seed), cancellationToken: TestContext.Current.CancellationToken);
    }

    private static double BestQuality(PopulationState<SelfAdaptiveCandidate<RealVector, RealVector>> state)
    {
        return state.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);
    }

    private static double MeanLogStepSize(PopulationState<SelfAdaptiveCandidate<RealVector, RealVector>> state, int position)
    {
        return state.Population.Candidates.Average(candidate => Math.Log(candidate.StrategyParameters[position]));
    }
}
