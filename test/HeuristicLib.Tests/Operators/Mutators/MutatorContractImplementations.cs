using CsCheck;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators;

public sealed class RealVectorMutatorContractTests
    : MutatorContractTests<RealVector, BoundedRealVectorSearchSpace, FuncProblem<RealVector, BoundedRealVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Mutation, RealVector>>> Mutators =
        new Dictionary<string, Func<IOperator<Mutation, RealVector>>>
        {
            ["BreederGeneticAlgorithm"] = () => new BreederGeneticAlgorithmMutator(),
            ["Gaussian"] = () => new GaussianMutator(0.5, 0.1),
            ["NonUniform"] = () => new NonUniformMutator(maximumIterations: 10),
            ["Polynomial"] = () => new PolynomialMutator { Eta = 20 },
            ["Uniform"] = () => new HEAL.HeuristicLib.Encodings.RealVectors.UniformMutator()
        };

    public static TheoryData<string> Names => new(Mutators.Keys);

    protected override BoundedRealVectorSearchSpace SearchSpace { get; } = new(4, -1.0, 1.0);
    protected override FuncProblem<RealVector, BoundedRealVectorSearchSpace> Problem => FuncProblem.Create((RealVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<RealVector> Members => Gen.Double[-1.0, 1.0].Array[4].Select(values => RealVector.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Mutation, RealVector>>> Implementations => Mutators;
}

public sealed class IntegerVectorMutatorContractTests
    : MutatorContractTests<IntegerVector, IntegerVectorSearchSpace, FuncProblem<IntegerVector, IntegerVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Mutation, IntegerVector>>> Mutators =
        new Dictionary<string, Func<IOperator<Mutation, IntegerVector>>>
        {
            ["RoundedNormal"] = () => new RoundedNormalMutator { Sigma = 0.5 },
            ["Uniform"] = () => new HEAL.HeuristicLib.Encodings.IntegerVectors.UniformMutator { Positions = 0.5 }
        };

    public static TheoryData<string> Names => new(Mutators.Keys);

    protected override IntegerVectorSearchSpace SearchSpace { get; } = new(4, -5, 5);
    protected override FuncProblem<IntegerVector, IntegerVectorSearchSpace> Problem => FuncProblem.Create((IntegerVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<IntegerVector> Members => Gen.Int[-5, 5].Array[4].Select(values => IntegerVector.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Mutation, IntegerVector>>> Implementations => Mutators;
}

public sealed class BoolVectorMutatorContractTests
    : MutatorContractTests<BoolVector, BoolVectorSearchSpace, FuncProblem<BoolVector, BoolVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Mutation, BoolVector>>> Mutators =
        new Dictionary<string, Func<IOperator<Mutation, BoolVector>>>
        {
            ["BitFlip"] = () => new BitFlipMutator { Positions = 0.5 }
        };

    public static TheoryData<string> Names => new(Mutators.Keys);

    protected override BoolVectorSearchSpace SearchSpace { get; } = new(4);
    protected override FuncProblem<BoolVector, BoolVectorSearchSpace> Problem => FuncProblem.Create((BoolVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<BoolVector> Members => Gen.Bool.Array[4].Select(values => BoolVector.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Mutation, BoolVector>>> Implementations => Mutators;

    // BitSwap requires the cardinality-bearing search space at resolution; the other fixture exercises it.
    protected override IReadOnlyDictionary<Type, string> GuardExemptions => new Dictionary<Type, string>
    {
        [typeof(BitSwapMutator)] = "Requires FixedCardinalityBoolVectorSearchSpace; covered by FixedCardinalityBoolVectorMutatorContractTests."
    };
}

public sealed class PermutationMutatorContractTests
    : MutatorContractTests<Permutation, PermutationSearchSpace, FuncProblem<Permutation, PermutationSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Mutation, Permutation>>> Mutators =
        new Dictionary<string, Func<IOperator<Mutation, Permutation>>>
        {
            ["Insertion"] = () => new InsertionMutator(),
            ["Inversion"] = () => new InversionMutator(),
            ["Scramble"] = () => new ScrambleMutator(),
            ["Swap"] = () => new SwapMutator(),
            ["Swap3"] = () => new Swap3Mutator(),
            ["Translocation"] = () => new TranslocationMutator(),
            ["TranslocationInversion"] = () => new TranslocationInversionMutator()
        };

    public static TheoryData<string> Names => new(Mutators.Keys);

    protected override PermutationSearchSpace SearchSpace { get; } = new(4);
    protected override FuncProblem<Permutation, PermutationSearchSpace> Problem => FuncProblem.Create((Permutation _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<Permutation> Members => Gen.Shuffle(Enumerable.Range(0, 4).ToList()).Select(values => Permutation.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Mutation, Permutation>>> Implementations => Mutators;
}

public sealed class FixedCardinalityBoolVectorMutatorContractTests
    : MutatorContractTests<BoolVector, FixedCardinalityBoolVectorSearchSpace, FuncProblem<BoolVector, FixedCardinalityBoolVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Mutation, BoolVector>>> Mutators =
        new Dictionary<string, Func<IOperator<Mutation, BoolVector>>>
        {
            ["BitSwap"] = () => new BitSwapMutator(),
            ["BitFlip"] = () => new BitFlipMutator { Positions = 0.5 }
        };

    public static TheoryData<string> Names => new(Mutators.Keys);

    protected override FixedCardinalityBoolVectorSearchSpace SearchSpace { get; } = new(4, 2);
    protected override FuncProblem<BoolVector, FixedCardinalityBoolVectorSearchSpace> Problem => FuncProblem.Create((BoolVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<BoolVector> Members => Gen.Shuffle(new List<bool> { false, false, true, true }).Select(values => BoolVector.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Mutation, BoolVector>>> Implementations => Mutators;
    // Observed for M1-M4: resolution throws InvalidOperationException because BitFlip is bound to
    // BoolVectorSearchSpace, which is not a base of FixedCardinalityBoolVectorSearchSpace. It also disclaims cardinality.
    protected override IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions =>
        new Dictionary<(string, string), string>
        {
            [(nameof(Batch_ReturnsOneResultPerParent), "BitFlip")] = "Resolution rejects BoolVectorSearchSpace operator over FixedCardinalityBoolVectorSearchSpace.",
            [(nameof(SameSeed_ReproducesResults), "BitFlip")] = "Resolution rejects BoolVectorSearchSpace operator over FixedCardinalityBoolVectorSearchSpace.",
            [(nameof(DeclaredInvariants_HoldAfterMutation), "BitFlip")] = "Resolution rejects BoolVectorSearchSpace operator over FixedCardinalityBoolVectorSearchSpace.",
            [(nameof(Results_AreSearchSpaceMembers), "BitFlip")] = "Resolution rejects the search space; BitFlip also explicitly does not preserve cardinality."
        };
}
