using CsCheck;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Tests.Operators.Crossovers;

public sealed class RealVectorCrossoverContractTests
    : CrossoverContractTests<RealVector, BoundedRealVectorSearchSpace, FuncProblem<RealVector, BoundedRealVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Crossover, RealVector>>> Crossovers =
        new Dictionary<string, Func<IOperator<Crossover, RealVector>>>
        {
            ["BlendAlpha"] = () => new BlendAlphaCrossover { Alpha = 0.5 },
            ["BlendAlphaBeta"] = () => new BlendAlphaBetaCrossover { Alpha = 0.75, Beta = 0.25 },
            ["Discrete"] = () => new HEAL.HeuristicLib.Encodings.RealVectors.DiscreteCrossover(),
            ["Heuristic"] = () => new HeuristicCrossover(),
            ["Local"] = () => new LocalCrossover(),
            ["RandomConvex"] = () => new RandomConvexCrossover(),
            ["UniformArithmetic"] = () => new UniformArithmeticCrossover { Alpha = 0.5, Positions = 0.5 },
            ["SimulatedBinary"] = () => new SimulatedBinaryCrossover { Contiguity = 3 },
            ["SelfAdaptiveSimulatedBinary"] = () => new SelfAdaptiveSimulatedBinaryCrossover { Eta = 15, ProbVar = 0.5, ProbExch = 0.5, ProbBin = 0.5 },
            ["SinglePoint"] = () => new HEAL.HeuristicLib.Encodings.RealVectors.SinglePointCrossover()
        };

    public static TheoryData<string> Names => new(Crossovers.Keys);

    // Each coordinate has its own bounds and the third is fixed, so membership checks per-coordinate clamping.
    protected override BoundedRealVectorSearchSpace SearchSpace { get; } = new(4, RealVector.Create(-1.0, 0.0, 2.0, -5.0), RealVector.Create(1.0, 8.0, 2.0, 5.0));
    protected override FuncProblem<RealVector, BoundedRealVectorSearchSpace> Problem => FuncProblem.Create((RealVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<RealVector> Members => Gen.Select(Gen.Double[-1.0, 1.0], Gen.Double[0.0, 8.0], Gen.Double[-5.0, 5.0], (a, b, d) => RealVector.Create(a, b, 2.0, d));
    protected override IReadOnlyDictionary<string, Func<IOperator<Crossover, RealVector>>> Implementations => Crossovers;
    // Reviewed CrossParents/Cross: equal parents collapse blends or preserve copied positions.
    protected override IReadOnlySet<string> IdempotentImplementations { get; } = new HashSet<string> { "BlendAlpha", "BlendAlphaBeta", "Discrete", "Heuristic", "Local", "RandomConvex", "UniformArithmetic", "SimulatedBinary", "SelfAdaptiveSimulatedBinary", "SinglePoint" };

    // Observed C4 failure: generated members of [-1,1]^4 produce a child outside the bounds.
    // Not applicable by design: SBX's XML remarks explicitly require a separate clamp.
    protected override IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions =>
        new Dictionary<(string, string), string>
        {
            [(nameof(Results_AreSearchSpaceMembers), "SimulatedBinary")] = "Unclamped SBX can produce out-of-bounds children; documented design."
        };
}

public sealed class IntegerVectorCrossoverContractTests
    : CrossoverContractTests<IntegerVector, IntegerVectorSearchSpace, FuncProblem<IntegerVector, IntegerVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Crossover, IntegerVector>>> Crossovers =
        new Dictionary<string, Func<IOperator<Crossover, IntegerVector>>>
        {
            ["Discrete"] = () => new HEAL.HeuristicLib.Encodings.IntegerVectors.DiscreteCrossover(),
            ["SinglePoint"] = () => new HEAL.HeuristicLib.Encodings.IntegerVectors.SinglePointCrossover(),
            ["RoundedBlendAlpha"] = () => new RoundedBlendAlphaCrossover { Alpha = 0.5 },
            ["RoundedBlendAlphaBeta"] = () => new RoundedBlendAlphaBetaCrossover { Alpha = 0.75, Beta = 0.25 },
            ["RoundedHeuristic"] = () => new RoundedHeuristicCrossover(),
            ["RoundedLocal"] = () => new RoundedLocalCrossover(),
            ["RoundedUniformArithmetic"] = () => new RoundedUniformArithmeticCrossover { Alpha = 0.5, Positions = 0.5 }
        };

    public static TheoryData<string> Names => new(Crossovers.Keys);

    // Each coordinate has its own bounds and the third is fixed, so membership checks per-coordinate clamping.
    protected override IntegerVectorSearchSpace SearchSpace { get; } = new(4, IntegerVector.Create(-5, 0, 3, -20), IntegerVector.Create(5, 8, 3, -10));
    protected override FuncProblem<IntegerVector, IntegerVectorSearchSpace> Problem => FuncProblem.Create((IntegerVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<IntegerVector> Members => Gen.Select(Gen.Int[-5, 5], Gen.Int[0, 8], Gen.Int[-20, -10], (a, b, d) => IntegerVector.Create(a, b, 3, d));
    protected override IReadOnlyDictionary<string, Func<IOperator<Crossover, IntegerVector>>> Implementations => Crossovers;
    // Reviewed CrossParents/Cross: equal parents collapse blends or preserve copied positions.
    protected override IReadOnlySet<string> IdempotentImplementations { get; } = new HashSet<string> { "Discrete", "SinglePoint", "RoundedBlendAlpha", "RoundedBlendAlphaBeta", "RoundedHeuristic", "RoundedLocal", "RoundedUniformArithmetic" };
}

public sealed class BoolVectorCrossoverContractTests
    : CrossoverContractTests<BoolVector, BoolVectorSearchSpace, FuncProblem<BoolVector, BoolVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Crossover, BoolVector>>> Crossovers =
        new Dictionary<string, Func<IOperator<Crossover, BoolVector>>>
        {
            ["BitUniform"] = () => new BitUniformCrossover(),
            ["NPoint"] = () => new NPointCrossover()
        };

    public static TheoryData<string> Names => new(Crossovers.Keys);

    protected override BoolVectorSearchSpace SearchSpace { get; } = new(4);
    protected override FuncProblem<BoolVector, BoolVectorSearchSpace> Problem => FuncProblem.Create((BoolVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<BoolVector> Members => Gen.Bool.Array[4].Select(values => BoolVector.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Crossover, BoolVector>>> Implementations => Crossovers;
    // Reviewed CrossParents/Cross: equal parents collapse blends or preserve copied positions.
    protected override IReadOnlySet<string> IdempotentImplementations { get; } = new HashSet<string> { "BitUniform", "NPoint" };
}

public sealed class PermutationCrossoverContractTests
    : CrossoverContractTests<Permutation, PermutationSearchSpace, FuncProblem<Permutation, PermutationSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Crossover, Permutation>>> Crossovers =
        new Dictionary<string, Func<IOperator<Crossover, Permutation>>>
        {
            ["Cosa"] = () => new CosaCrossover(),
            ["Cyclic"] = () => new CyclicCrossover(),
            ["Cyclic2"] = () => new CyclicCrossover2(),
            ["EdgeRecombination"] = () => new EdgeRecombinationCrossover(),
            ["MaximalPreservative"] = () => new MaximalPreservativeCrossover(),
            ["Order"] = () => new OrderCrossover(),
            ["Order2"] = () => new OrderCrossover2(),
            ["OrderBased"] = () => new OrderBasedCrossover(),
            ["PartiallyMatched"] = () => new PartiallyMatchedCrossover(),
            ["PositionBased"] = () => new PositionBasedCrossover(),
            ["UniformLike"] = () => new UniformLikeCrossover()
        };

    public static TheoryData<string> Names => new(Crossovers.Keys);

    protected override PermutationSearchSpace SearchSpace { get; } = new(4);
    protected override FuncProblem<Permutation, PermutationSearchSpace> Problem => FuncProblem.Create((Permutation _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<Permutation> Members => Gen.Shuffle(Enumerable.Range(0, 4).ToList()).Select(values => Permutation.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Crossover, Permutation>>> Implementations => Crossovers;
    // Position-preserving crossovers reproduce equal parents; edge recombination chooses a random tour start and either orientation.
    protected override IReadOnlySet<string> IdempotentImplementations { get; } = new HashSet<string>
    {
        "Cosa", "Cyclic", "Cyclic2", "MaximalPreservative", "Order", "Order2", "OrderBased", "PartiallyMatched", "PositionBased", "UniformLike"
    };
}

public sealed class FixedCardinalityBoolVectorCrossoverContractTests
    : CrossoverContractTests<BoolVector, FixedCardinalityBoolVectorSearchSpace, FuncProblem<BoolVector, FixedCardinalityBoolVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Crossover, BoolVector>>> Crossovers =
        new Dictionary<string, Func<IOperator<Crossover, BoolVector>>>
        {
            ["BitUniform"] = () => new BitUniformCrossover(),
            ["SelectFirstParent"] = () => new SelectFirstParentCrossover<BoolVector>()
        };

    public static TheoryData<string> Names => new(Crossovers.Keys);

    protected override FixedCardinalityBoolVectorSearchSpace SearchSpace { get; } = new(4, 2);
    protected override FuncProblem<BoolVector, FixedCardinalityBoolVectorSearchSpace> Problem => FuncProblem.Create((BoolVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<BoolVector> Members => Gen.Shuffle(new List<bool> { false, false, true, true }).Select(values => BoolVector.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Crossover, BoolVector>>> Implementations => Crossovers;
    // Reviewed CrossParents/Cross: equal parents collapse blends or preserve copied positions.
    protected override IReadOnlySet<string> IdempotentImplementations { get; } = new HashSet<string> { "BitUniform", "SelectFirstParent" };

    // NPoint is bound to plain bool vectors and disclaims cardinality; the BoolVector fixture exercises it.
    protected override IReadOnlyDictionary<Type, string> GuardExemptions => new Dictionary<Type, string>
    {
        [typeof(NPointCrossover)] = "Disclaims cardinality; covered by BoolVectorCrossoverContractTests."
    };

    // Observed C1-C5: resolution throws InvalidOperationException because BitUniform requires
    // BoolVectorSearchSpace. Not applicable to this run signature; C4 also disclaims cardinality.
    protected override IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions =>
        new Dictionary<(string, string), string>
        {
            [(nameof(Batch_ReturnsOneChildPerPair), "BitUniform")] = "Resolution rejects BoolVectorSearchSpace operator over FixedCardinalityBoolVectorSearchSpace.",
            [(nameof(SameSeed_ReproducesResults), "BitUniform")] = "Resolution rejects BoolVectorSearchSpace operator over FixedCardinalityBoolVectorSearchSpace.",
            [(nameof(DeclaredInvariants_HoldAfterCrossover), "BitUniform")] = "Resolution rejects BoolVectorSearchSpace operator over FixedCardinalityBoolVectorSearchSpace.",
            [(nameof(Results_AreSearchSpaceMembers), "BitUniform")] = "Resolution rejects the search space; BitUniform also disclaims cardinality.",
            [(nameof(EqualParents_ReproduceTheParentWhereDeclared), "BitUniform")] = "Resolution rejects BoolVectorSearchSpace operator over FixedCardinalityBoolVectorSearchSpace."
        };
}
