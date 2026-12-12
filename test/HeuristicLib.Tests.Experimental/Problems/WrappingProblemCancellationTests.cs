using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.MetaOptimization;
using HEAL.HeuristicLib.SearchSpaces;
using IntegerVector = HEAL.HeuristicLib.Encodings.IntegerVectors.IntegerVector;
using PairSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.Experimental.Problems;

// Canceling a run has to reach the innermost problem, so everything that evaluates on another problem passes its token on.
public class WrappingProblemCancellationTests
{
    [Fact]
    public void DecodedProblem_PassesTheTokenOn()
    {
        using var cancellation = new CancellationTokenSource();
        var inner = new TokenRecordingProblem<Permutation, PermutationSearchSpace>(new PermutationSearchSpace(2));
        IProblem<RealVector, BoundedRealVectorSearchSpace> problem = new DecodedProblem<RealVector, BoundedRealVectorSearchSpace, Permutation, PermutationSearchSpace>(inner, RandomKeys.Instance);

        _ = problem.Evaluate([new RealVector(0.1, 0.2)], RandomNumberGenerator.Create(42), cancellation.Token);

        inner.Token.ShouldBe(cancellation.Token);
    }

    [Fact]
    public void ComponentProblem_PassesTheTokenOn()
    {
        using var cancellation = new CancellationTokenSource();
        var part = new BoundedRealVectorSearchSpace(1, 0, 1);
        var inner = new TokenRecordingProblem<CompositeCandidate<RealVector, RealVector>, PairSpace>(new PairSpace(part, part));
        var problem = new ComponentProblem<CompositeCandidate<RealVector, RealVector>, PairSpace, RealVector, BoundedRealVectorSearchSpace>(inner, PairSpace.Part1)
            .InContext(new CompositeCandidate<RealVector, RealVector>(new RealVector(0.1), new RealVector(0.2)));

        _ = problem.Evaluate([new RealVector(0.3)], RandomNumberGenerator.Create(42), cancellation.Token);

        inner.Token.ShouldBe(cancellation.Token);
    }

    [Fact]
    public void TunableProblem_PassesTheTokenToTheInnerExecutor()
    {
        using var cancellation = new CancellationTokenSource();
        var inner = new TokenRecordingProblem<RealVector, BoundedRealVectorSearchSpace>(new BoundedRealVectorSearchSpace(2, 0, 1));
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            PopulationSize = 2,
            Creator = new UniformDistributedCreator(),
            Crossover = new SinglePointCrossover(),
            Mutator = new GaussianMutator(positions: 1.0, mutationStrength: 0.1),
            Selector = new TournamentSelector<RealVector>(2),
            Elites = 1,
            MaximumGenerations = 1
        };
        var problem = algorithm.AsTunable()
            .VaryBy("PopulationSize", ParameterRange.Between(2, 3))
            .AsProblem(inner.Objective, (configuration, random, ct) =>
            {
                var executor = ResolutionScope.Create(ct)
                    .Resolve<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>, PopulationState<RealVector>>(configuration, inner);
                return executor.RunStreamingAsync(random, ct: ct).ToBlockingEnumerable(ct).Last().Population.EvaluatedCandidates[0].ObjectiveVector;
            });

        _ = problem.Evaluate([new CompositeCandidate<RealVector, IntegerVector>(new RealVector([]), new IntegerVector(2))], RandomNumberGenerator.Create(42), cancellation.Token);

        inner.Token.ShouldBe(cancellation.Token);
    }

    [Fact]
    public void MoveEvaluation_PassesTheTokenOfItsScopeOn()
    {
        using var cancellation = new CancellationTokenSource();
        var inner = new TokenRecordingProblem<Permutation, PermutationSearchSpace>(new PermutationSearchSpace(3));
        var neighborhood = new Swap2PermutationNeighborhood();
        var scope = ResolutionScope.Create(cancellation.Token).For<Permutation, PermutationSearchSpace, IProblem<Permutation, PermutationSearchSpace>>(inner);
        Permutation candidate = [0, 1, 2];
        var move = scope.Resolve(neighborhood.MoveCreator).Moves(candidate, RandomNumberGenerator.Create(42)).First();

        _ = scope.Resolve(neighborhood.MoveEvaluator).Evaluate(0.0, candidate, move, RandomNumberGenerator.Create(42));

        inner.Token.ShouldBe(cancellation.Token);
    }

    private sealed class TokenRecordingProblem<TCandidate, TSearchSpace>(TSearchSpace searchSpace) : IProblem<TCandidate, TSearchSpace>
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        public CancellationToken? Token { get; private set; }

        public TSearchSpace SearchSpace => searchSpace;

        public ObjectiveDirections Objective => SingleObjective.Minimize;

        public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            Token = cancellationToken;
            return [.. candidates.Select(static _ => (ObjectiveVector)0.0)];
        }
    }
}
