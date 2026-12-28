using HEAL.HeuristicLib.Decoding;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Decoding;

public class DecodingEvaluatorTests
{
    // Random keys serve every permutation problem, and the evaluator needs this one.
    [Fact]
    public void ForAProblem_AcceptsAnEvaluatorOfTheConcreteProblem()
    {
        var problem = new NoisyDigitsProblem().DecodedBy(RandomKeys.Instance);
        var evaluator = new ProblemEvaluator<Permutation, PermutationSearchSpace, NoisyDigitsProblem>();

        ShouldRunAsWithoutADecodingEvaluator(DecodingEvaluator.For(problem, evaluator), problem);
    }

    [Fact]
    public void ForADecoder_RunsOnTheDecodedProblemOfAnyProblemItServes()
    {
        var problem = new NoisyDigitsProblem().DecodedBy(RandomKeys.Instance);

        ShouldRunAsWithoutADecodingEvaluator(DecodingEvaluator.For(RandomKeys.Instance, new ProblemEvaluator<Permutation>()), problem);
    }

    [Fact]
    public void OnAProblemDecodedTwice_EvaluatesTheCandidatesOfTheProblemThroughBothLevels()
    {
        var evaluations = 0;
        var keys = DecodingTestProblems.Digits(onEvaluation: () => Interlocked.Increment(ref evaluations)).DecodedBy(RandomKeys.Instance);
        var reversedKeys = keys.DecodedBy(new ReversedKeys());
        var cachedOrders = DecodingEvaluator.For(keys, new ProblemEvaluator<Permutation>().Cached());

        ShouldRunAsWithoutADecodingEvaluator(DecodingEvaluator.For(reversedKeys, cachedOrders), reversedKeys, () => evaluations = 0);

        // There are 24 permutations of length 4, and the run evaluates more key vectors.
        evaluations.ShouldBeInRange(1, 24);
    }

    [Fact]
    public void OnAProblemThatIsNotDecoded_IsReportedByValidation()
    {
        var problem = FuncProblem.Create((RealVector keys) => keys[0], new BoundedRealVectorSearchSpace(4, 0, 1), SingleObjective.Minimize);
        var algorithm = DecodingTestProblems.KeyAlgorithm(DecodingEvaluator.For(RandomKeys.Instance, new ProblemEvaluator<Permutation>()));

        algorithm.Validate(problem).Diagnostics.ShouldHaveSingleItem().Path.ShouldBe("Evaluator");
    }

    private static void ShouldRunAsWithoutADecodingEvaluator<TProblem>(IOperator<Evaluation, RealVector> evaluator, Problem<TProblem, RealVector, BoundedRealVectorSearchSpace> problem, Action? betweenRuns = null)
        where TProblem : Problem<TProblem, RealVector, BoundedRealVectorSearchSpace>
    {
        var expected = Run(DecodingTestProblems.KeyAlgorithm());
        betweenRuns?.Invoke();

        Run(DecodingTestProblems.KeyAlgorithm(evaluator)).ShouldBe(expected);

        ValueArray<EvaluatedCandidate<RealVector>> Run(GeneticAlgorithm<RealVector> algorithm)
        {
            return [.. algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken).Population.EvaluatedCandidates];
        }
    }
}
