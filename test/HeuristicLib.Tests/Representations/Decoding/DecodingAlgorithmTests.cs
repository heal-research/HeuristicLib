using HEAL.HeuristicLib.Decoding;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Decoding;

public class DecodingAlgorithmTests
{
    [Fact]
    public void Decoded_RunsLikeTheAlgorithmOnTheDecodedProblem()
    {
        var problem = new NoisyDigitsProblem();
        var algorithm = DecodingTestProblems.KeyAlgorithm();

        var state = Run(algorithm.Decoded(RandomKeys.Instance), problem);

        state.Population.EvaluatedCandidates.ShouldBe(Run(algorithm, problem.DecodedBy(RandomKeys.Instance)).Population.EvaluatedCandidates);
    }

    // The decoder next to the algorithm is the innermost one, as on a problem that is decoded twice.
    [Fact]
    public void DecodedTwice_RunsLikeTheAlgorithmOnTheProblemDecodedTwice()
    {
        var problem = new NoisyDigitsProblem();
        var algorithm = DecodingTestProblems.KeyAlgorithm();

        var state = Run(algorithm.Decoded(new ReversedKeys()).Decoded(RandomKeys.Instance), problem);

        state.Population.EvaluatedCandidates.ShouldBe(Run(algorithm, problem.DecodedBy(RandomKeys.Instance).DecodedBy(new ReversedKeys())).Population.EvaluatedCandidates);
    }

    // Every turn works on the same five genotypes, so a cache that all turns share evaluates each once. Around the decoding
    // algorithm, a cache of genotypes cannot be shared, because each turn binds a decoded problem of its own, but a cache of
    // the decoded candidates can.
    [Fact]
    public void SharedCache_ServesAllTurns_UnlessItCachesGenotypesInsideADecodingAlgorithm()
    {
        var evaluations = 0;
        var problem = DecodingTestProblems.Digits(onEvaluation: () => Interlocked.Increment(ref evaluations));
        var genotypeCache = new ProblemEvaluator<RealVector>().Cached();
        var candidateCache = new ProblemEvaluator<Permutation>().Cached();
        ValueArray<RealVector> genotypes = [[0.1, 0.2, 0.3, 0.4], [0.2, 0.1, 0.3, 0.4], [0.3, 0.2, 0.1, 0.4], [0.4, 0.3, 0.2, 0.1], [0.1, 0.4, 0.2, 0.3]];
        var algorithm = EvolutionStrategy.Create(
            new PredefinedCandidatesCreator<RealVector>(genotypes, new UniformDistributedCreator()), new NoChangeOperator<Mutation, RealVector>(),
            evaluator: genotypeCache, populationSize: 5, numberOfOffspring: 5, maximumGenerations: 2);
        var cachingCandidates = algorithm with { Evaluator = DecodingEvaluator.For(RandomKeys.Instance, candidateCache) };

        EvaluationsOf(() => Run(ThreeTurns(algorithm).Sharing(genotypeCache), problem.DecodedBy(RandomKeys.Instance))).ShouldBe(5);
        EvaluationsOf(() => Run(ThreeTurns(algorithm.Decoded(RandomKeys.Instance)).Sharing(genotypeCache), problem)).ShouldBeGreaterThan(5);
        EvaluationsOf(() => Run(ThreeTurns(cachingCandidates.Decoded(RandomKeys.Instance)).Sharing(candidateCache), problem)).ShouldBe(5);

        int EvaluationsOf(Action run)
        {
            evaluations = 0;
            run();
            return evaluations;
        }

        static CycleAlgorithm<TCandidate, PopulationState<RealVector>> ThreeTurns<TCandidate>(IAlgorithm<TCandidate, PopulationState<RealVector>> turn)
        {
            return CycleAlgorithm.Create(turn) with { MaximumCycles = 3 };
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cancellation_StopsBeforeTheNextDecode(bool withDecodingEvaluator)
    {
        using var cancellation = new CancellationTokenSource();
        var decoder = new CancelingKeys(cancellation);
        var algorithm = DecodingTestProblems.KeyAlgorithm(withDecodingEvaluator ? DecodingEvaluator.For(decoder, new ProblemEvaluator<Permutation>()) : null);

        Should.Throw<OperationCanceledException>(() =>
        {
            algorithm.Decoded(decoder).RunToCompletion(DecodingTestProblems.Digits(), RandomNumberGenerator.Create(1), cancellationToken: cancellation.Token);
        });

        decoder.Decodes.ShouldBe(1);
    }

    private static PopulationState<RealVector> Run<TProblem, TCandidate, TSearchSpace>(IAlgorithm<TCandidate, PopulationState<RealVector>> algorithm, Problem<TProblem, TCandidate, TSearchSpace> problem)
        where TProblem : Problem<TProblem, TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        return algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);
    }
}
