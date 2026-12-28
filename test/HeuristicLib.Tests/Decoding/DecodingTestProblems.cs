using HEAL.HeuristicLib.Decoding;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.RealVectors;

namespace HEAL.HeuristicLib.Tests.Decoding;

internal static class DecodingTestProblems
{
    // Reads a permutation of length 4 as a decimal number, so each permutation has its own objective value.
    public static FuncProblem<Permutation, PermutationSearchSpace> Digits(ObjectiveDirections? objective = null, Action? onEvaluation = null)
    {
        return FuncProblem.Create(
            (Permutation order) =>
            {
                onEvaluation?.Invoke();
                return order.Aggregate(0.0, (number, digit) => (10 * number) + digit);
            },
            new PermutationSearchSpace(4),
            objective ?? SingleObjective.Minimize);
    }

    public static GeneticAlgorithm<RealVector> KeyAlgorithm(IOperator<Evaluation, RealVector>? evaluator = null, int maximumGenerations = 5)
    {
        return GeneticAlgorithm.Create(new UniformDistributedCreator(), new UniformArithmeticCrossover(), new GaussianMutator(0.2, 0.1),
            evaluator: evaluator, populationSize: 10, maximumGenerations: maximumGenerations);
    }
}

// The number of Digits plus noise, so results also depend on the random numbers the
// problem receives.
internal sealed class NoisyDigitsProblem()
    : SingleSolutionProblem<NoisyDigitsProblem, Permutation, PermutationSearchSpace>(SingleObjective.Minimize, new PermutationSearchSpace(4))
{
    public override ObjectiveVector Evaluate(Permutation candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return candidate.Aggregate(0.0, (number, digit) => (10 * number) + digit) + random.NextDouble();
    }
}

// Reverses the keys.
internal sealed record ReversedKeys : IDecoder<RealVector, BoundedRealVectorSearchSpace, RealVector, BoundedRealVectorSearchSpace>
{
    public BoundedRealVectorSearchSpace DeriveSearchSpace(BoundedRealVectorSearchSpace searchSpace) => searchSpace;

    public RealVector Decode(RealVector genotype, BoundedRealVectorSearchSpace searchSpace) => new(genotype.Reverse());
}

// Random keys that cancel in their first decode. A class, because it counts.
internal sealed class CancelingKeys(CancellationTokenSource cancellation) : IDecoder<RealVector, BoundedRealVectorSearchSpace, Permutation, PermutationSearchSpace>
{
    public int Decodes { get; private set; }

    public BoundedRealVectorSearchSpace DeriveSearchSpace(PermutationSearchSpace searchSpace) => RandomKeys.Instance.DeriveSearchSpace(searchSpace);

    public Permutation Decode(RealVector genotype, PermutationSearchSpace searchSpace)
    {
        Decodes++;
        cancellation.Cancel();
        return RandomKeys.Instance.Decode(genotype, searchSpace);
    }
}
