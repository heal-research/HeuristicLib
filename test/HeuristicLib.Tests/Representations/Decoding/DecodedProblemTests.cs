using HEAL.HeuristicLib.Decoding;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Decoding;

public class DecodedProblemTests
{
    [Fact]
    public void Evaluate_EvaluatesTheCandidatesTheGenotypesRepresent()
    {
        var decoded = DecodingTestProblems.Digits(SingleObjective.Maximize).DecodedBy(RandomKeys.Instance);

        decoded.SearchSpace.ShouldBe(new BoundedRealVectorSearchSpace(4, 0, 1));
        decoded.Objective.ShouldBe(SingleObjective.Maximize);
        // The keys sort into the permutations 1032 and 0123.
        decoded.Evaluate([[0.3, 0.1, 0.9, 0.5], [0.1, 0.2, 0.3, 0.4]], RandomNumberGenerator.Create(1), TestContext.Current.CancellationToken)
            .Select(objectives => objectives[0]).ShouldBe([1032, 123]);
    }

    [Fact]
    public void Evaluate_GivesTheProblemTheRandomNumbersItReceives()
    {
        var problem = new NoisyDigitsProblem();
        var decoded = problem.DecodedBy(RandomKeys.Instance);
        ValueArray<RealVector> genotypes = [[0.3, 0.1, 0.9, 0.5], [0.1, 0.2, 0.3, 0.4]];

        decoded.Evaluate(genotypes, RandomNumberGenerator.Create(1), TestContext.Current.CancellationToken)
            .ShouldBe(problem.Evaluate([[1, 0, 3, 2], [0, 1, 2, 3]], RandomNumberGenerator.Create(1), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void DecodedTwice_DecodesThroughBothDecoders()
    {
        var decoded = DecodingTestProblems.Digits().DecodedBy(RandomKeys.Instance).DecodedBy(new ReversedKeys());

        RealVector keys = decoded.Decode([0.5, 0.9, 0.1, 0.3]);

        keys.ShouldBe([0.3, 0.1, 0.9, 0.5]);
        decoded.Evaluate([[0.5, 0.9, 0.1, 0.3]], RandomNumberGenerator.Create(1), TestContext.Current.CancellationToken)[0][0].ShouldBe(1032);
    }

    [Fact]
    public void Evaluate_PassesTheTokenOn()
    {
        using var cancellation = new CancellationTokenSource();
        CancellationToken? received = null;
        var problem = new TokenRecordingProblem(token => received = token);

        _ = problem.DecodedBy(RandomKeys.Instance).Evaluate([[0.1, 0.2]], RandomNumberGenerator.Create(1), cancellation.Token);

        received.ShouldBe(cancellation.Token);
    }

    [Fact]
    public void Decode_StopsBeforeTheNextGenotypeWhenCanceled()
    {
        using var cancellation = new CancellationTokenSource();
        var decoder = new CancelingKeys(cancellation);
        var decoded = DecodingTestProblems.Digits().DecodedBy(decoder);

        Should.Throw<OperationCanceledException>(() =>
        {
            decoded.Decode([[0.1, 0.2, 0.3, 0.4], [0.4, 0.3, 0.2, 0.1]], cancellation.Token);
        });

        decoder.Decodes.ShouldBe(1);
    }

    // Decoding problems of different types as IProblem gives them one type, so one experiment and evaluator serve them all.
    [Fact]
    public void DecodedBy_AcceptsProblemsOfDifferentTypes()
    {
        IProblem<Permutation, PermutationSearchSpace>[] problems = [DecodingTestProblems.Digits(), new NoisyDigitsProblem()];
        var decoded = problems.Select(problem => problem.DecodedBy(RandomKeys.Instance)).ToArray();
        var algorithm = DecodingTestProblems.KeyAlgorithm(DecodingEvaluator.For(RandomKeys.Instance, new ProblemEvaluator<Permutation>()));

        var results = algorithm.Repeat(1).CreateRun(decoded, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken).Complete();

        results.Select(result => result.Trial.Problem.Problem).ShouldBe(problems);
    }

    [Fact]
    public void Validation_ChecksAnAlgorithmAgainstTheObjectiveOfTheProblem()
    {
        var algorithm = DecodingTestProblems.KeyAlgorithm();
        var twoObjectives = FuncProblem.Create((Permutation order) => new ObjectiveVector(order[0], order[1]), new PermutationSearchSpace(4), MultiObjective.Create(false, false));

        algorithm.Validate(DecodingTestProblems.Digits().DecodedBy(RandomKeys.Instance)).IsValid.ShouldBeTrue();
        algorithm.Validate(twoObjectives.DecodedBy(RandomKeys.Instance)).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void For_RecommendsTheOperatorsOfTheGenotypeSearchSpace()
    {
        var decoded = DecodingTestProblems.Digits().DecodedBy(new RotatedOrder());

        GeneticAlgorithm.For(decoded).Creator.ShouldBeOfType<RandomPermutationCreator>();
    }

    private sealed record RotatedOrder : IDecoder<Permutation, PermutationSearchSpace, Permutation, PermutationSearchSpace>
    {
        public PermutationSearchSpace DeriveSearchSpace(PermutationSearchSpace searchSpace) => searchSpace;

        public Permutation Decode(Permutation genotype, PermutationSearchSpace searchSpace) => [.. genotype.Skip(1), genotype[0]];
    }

    private sealed class TokenRecordingProblem(Action<CancellationToken> record)
        : Problem<TokenRecordingProblem, Permutation, PermutationSearchSpace>(SingleObjective.Minimize, new PermutationSearchSpace(2))
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<Permutation> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            record(cancellationToken);
            return [.. candidates.Select(static _ => new ObjectiveVector(0.0))];
        }
    }
}
