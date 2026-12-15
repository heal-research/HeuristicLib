using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Analysis;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes;

public sealed class DecoderSpecs(ITestOutputHelper output)
{
    // A real-vector genetic algorithm solves a traveling salesman problem through random keys. The results hold the keys,
    // and the decoder gives the tour they represent.
    [Fact]
    public void RandomKeys_LetARealVectorAlgorithmSolveAPermutationProblem()
    {
        var problem = TravelingSalesmanProblem.CreateDefault();
        var algorithm = GeneticAlgorithm.Create(
                creator: new UniformDistributedCreator(),
                crossover: new UniformArithmeticCrossover(),
                mutator: new GaussianMutator(0.2, 0.1),
                populationSize: 50,
                maximumGenerations: 60)
            .Decoded(RandomKeys.Instance);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(3), cancellationToken: TestContext.Current.CancellationToken);

        var best = Best(state.Population, problem.Objective);
        var tour = RandomKeys.Instance.Decode(best.Candidate, problem.SearchSpace);
        output.WriteLine($"best tour length {best.ObjectiveVector[0]}");
        problem.SearchSpace.Contains(tour).ShouldBeTrue();
        problem.Evaluate(tour, RandomNumberGenerator.Create(0), TestContext.Current.CancellationToken)[0].ShouldBe(best.ObjectiveVector[0]);
    }

    // The wrapped algorithm evaluates genotypes, so its analyzers see genotypes: a self-adaptive candidate with its step
    // sizes.
    [Fact]
    public void BestSoFar_ObservesTheGenotypesOfADecodedRun()
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));
        var stepSizes = StepSizeSelfAdaptation.ForVectors();
        var algorithm = SelfAdaptiveSphereStrategy(stepSizes).Decoded(stepSizes);
        var bestSoFar = Analyzer.BestSoFar<SelfAdaptiveCandidate<RealVector, RealVector>>();

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(1), [bestSoFar], cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        run.Result(bestSoFar).Count.ShouldBeGreaterThan(0);
    }

    // A decoding evaluator in the wrapped algorithm evaluates the decoded candidates with an evaluator of the problem's
    // candidates, which analyzers of the problem's candidates observe.
    [Fact]
    public void BestSoFar_ObservesTheProblemsCandidatesThroughADecodingEvaluator()
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));
        var stepSizes = StepSizeSelfAdaptation.ForVectors();
        var algorithm = (SelfAdaptiveSphereStrategy(stepSizes) with { Evaluator = DecodingEvaluator.Create(stepSizes, new ProblemEvaluator<RealVector>()) })
            .Decoded(stepSizes);
        var bestSoFar = Analyzer.BestSoFar<RealVector>();

        var run = algorithm.CreateRun(problem, RandomNumberGenerator.Create(1), [bestSoFar], cancellationToken: TestContext.Current.CancellationToken);
        run.Complete();

        run.Result(bestSoFar).Count.ShouldBeGreaterThan(0);
    }

    // Caching belongs to the problem's candidates. Many key vectors sort into one permutation, so with a caching evaluator
    // inside a decoding evaluator the problem evaluates each permutation once.
    [Fact]
    public void CachingEvaluator_EvaluatesEachDecodedCandidateOnce()
    {
        var problem = new CountingPermutationProblem(length: 4);
        var algorithm = GeneticAlgorithm.Create(
                creator: new UniformDistributedCreator(),
                crossover: new SinglePointCrossover(),
                mutator: new GaussianMutator(1.0, 0.1),
                evaluator: DecodingEvaluator.Create(RandomKeys.Instance, new CachingEvaluator<Permutation>(new ProblemEvaluator<Permutation>())),
                populationSize: 20,
                maximumGenerations: 10)
            .Decoded(RandomKeys.Instance);

        algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(2), cancellationToken: TestContext.Current.CancellationToken);

        output.WriteLine($"problem evaluations: {problem.Evaluations}");
        problem.Evaluations.ShouldBeLessThanOrEqualTo(24);
    }

    // A decoding evaluator decodes with the decoder of the decoding algorithm it runs in; another decoder is rejected
    // when the run builds its executors.
    [Fact]
    public void DecodingEvaluator_RejectsAnotherDecoderThanTheDecodingAlgorithms()
    {
        var problem = new TestFunctionProblem(new SphereFunction(3));
        var stepSizes = StepSizeSelfAdaptation.ForVectors();
        var otherStepSizes = StepSizeSelfAdaptation.ForVectors(stepSizePerPosition: false);
        var algorithm = (SelfAdaptiveSphereStrategy(stepSizes) with { Evaluator = DecodingEvaluator.Create(otherStepSizes, new ProblemEvaluator<RealVector>()) })
            .Decoded(stepSizes);

        Should.Throw<InvalidOperationException>(() =>
        {
            algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);
        }).Message.ShouldContain("decoder");
    }

    // Decoders compose: a self-adaptive evolution strategy searches random keys for a traveling salesman problem.
    [Fact]
    public void ComposedDecoders_RunASelfAdaptiveEvolutionStrategyOnAPermutationProblem()
    {
        var problem = TravelingSalesmanProblem.CreateDefault();
        var stepSizes = StepSizeSelfAdaptation.ForVectors();
        var selfAdaptiveKeys = stepSizes.Then(RandomKeys.Instance);
        var algorithm = EvolutionStrategy.Create(
                creator: CompositeCreator.Create(
                    new UniformDistributedCreator().On(stepSizes.ObjectParameters),
                    new ConstantVectorCreator(0.3).On(stepSizes.StepSizes)),
                mutator: new LogNormalSelfAdaptiveMutator(),
                populationSize: 15,
                numberOfChildren: 60,
                maximumGenerations: 60)
            .Decoded(selfAdaptiveKeys);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(4), cancellationToken: TestContext.Current.CancellationToken);

        var best = Best(state.Population, problem.Objective);
        var tour = selfAdaptiveKeys.Decode(best.Candidate, problem.SearchSpace);
        output.WriteLine($"best tour length {best.ObjectiveVector[0]}");
        problem.SearchSpace.Contains(tour).ShouldBeTrue();
    }

    // Validation checks the wrapped algorithm's settings and operators against the genotype search space the decoder
    // derives. Random keys lie in [0, 1], so a creator of keys in [-1, 1] is reported, and the run does not start.
    [Fact]
    public void Validation_ChecksTheWrappedAlgorithmAgainstTheGenotypeSearchSpace()
    {
        var problem = TravelingSalesmanProblem.CreateDefault();
        var algorithm = GeneticAlgorithm.Create(
                creator: new UniformDistributedCreator { Minimum = [-1.0], Maximum = [1.0] },
                crossover: new UniformArithmeticCrossover(),
                mutator: new GaussianMutator(0.2, 0.1),
                populationSize: 50,
                maximumGenerations: 60)
            .Decoded(RandomKeys.Instance);

        var report = algorithm.Validate(problem);

        report.Diagnostics.Select(diagnostic => diagnostic.Path).ShouldBe(["Algorithm.Creator.Minimum", "Algorithm.Creator"]);
        report.Diagnostics[0].Message.ShouldContain("search space minimum");
        report.Diagnostics[1].Message.ShouldContain($"{nameof(UniformDistributedCreator)} does not ensure Bounds([0], [1])");
        Should.Throw<InvalidOperationException>(() =>
        {
            algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1));
        });
    }

    private static EvolutionStrategy<SelfAdaptiveCandidate<RealVector, RealVector>> SelfAdaptiveSphereStrategy(StepSizeSelfAdaptation<RealVector, BoundedRealVectorSearchSpace> stepSizes)
    {
        return EvolutionStrategy.Create(
            creator: CompositeCreator.Create(
                new UniformDistributedCreator().On(stepSizes.ObjectParameters),
                new ConstantVectorCreator(1.0).On(stepSizes.StepSizes)),
            mutator: new LogNormalSelfAdaptiveMutator(),
            populationSize: 5,
            numberOfChildren: 10,
            maximumGenerations: 10);
    }

    private static EvaluatedCandidate<TCandidate> Best<TCandidate>(Population<TCandidate> population, ObjectiveDirections objective)
    {
        return population.EvaluatedCandidates.MinBy(candidate => candidate.ObjectiveVector, objective.GetRequiredTotalOrder())!;
    }

    // Counts how many permutations it evaluates; the cost is the displacement from the identity.
    private sealed class CountingPermutationProblem(int length)
        : Problem<CountingPermutationProblem, Permutation, PermutationSearchSpace>(SingleObjective.Minimize, new PermutationSearchSpace(length))
    {
        private int evaluations;

        public int Evaluations => evaluations;

        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<Permutation> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            Interlocked.Add(ref evaluations, candidates.Count);
            return [.. candidates.Select(candidate => new ObjectiveVector(candidate.Select((element, position) => Math.Abs(element - position)).Sum()))];
        }
    }
}
