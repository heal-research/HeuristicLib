using CsCheck;
using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Tests.Operators.Creators;

public sealed class RealVectorCreatorContractTests
    : CreatorContractTests<RealVector, BoundedRealVectorSearchSpace, FuncProblem<RealVector, BoundedRealVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Creation, RealVector>>> Creators =
        new Dictionary<string, Func<IOperator<Creation, RealVector>>>
        {
            ["NormalDistributed"] = () => new HEAL.HeuristicLib.Encodings.RealVectors.NormalDistributedCreator(RealVector.Create(0.0), RealVector.Create(0.5)),
            ["UniformDistributed"] = () => new HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator()
        };

    public static TheoryData<string> Names => new(Creators.Keys);

    protected override BoundedRealVectorSearchSpace SearchSpace { get; } = new(4, -1.0, 1.0);
    protected override FuncProblem<RealVector, BoundedRealVectorSearchSpace> Problem => FuncProblem.Create((RealVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<RealVector> Members => Gen.Double[-1.0, 1.0].Array[4].Select(values => RealVector.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Creation, RealVector>>> Implementations => Creators;
}

public sealed class IntegerVectorCreatorContractTests
    : CreatorContractTests<IntegerVector, IntegerVectorSearchSpace, FuncProblem<IntegerVector, IntegerVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Creation, IntegerVector>>> Creators =
        new Dictionary<string, Func<IOperator<Creation, IntegerVector>>>
        {
            ["NormalDistributed"] = () => new HEAL.HeuristicLib.Encodings.IntegerVectors.NormalDistributedCreator(RealVector.Create(0.0), RealVector.Create(0.5)),
            ["UniformDistributed"] = () => new HEAL.HeuristicLib.Encodings.IntegerVectors.UniformDistributedCreator()
        };

    public static TheoryData<string> Names => new(Creators.Keys);

    protected override IntegerVectorSearchSpace SearchSpace { get; } = new(4, -5, 5);
    protected override FuncProblem<IntegerVector, IntegerVectorSearchSpace> Problem => FuncProblem.Create((IntegerVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<IntegerVector> Members => Gen.Int[-5, 5].Array[4].Select(values => IntegerVector.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Creation, IntegerVector>>> Implementations => Creators;
}

public sealed class BoolVectorCreatorContractTests
    : CreatorContractTests<BoolVector, BoolVectorSearchSpace, FuncProblem<BoolVector, BoolVectorSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Creation, BoolVector>>> Creators =
        new Dictionary<string, Func<IOperator<Creation, BoolVector>>>
        {
            ["RandomBoolVector"] = () => new RandomBoolVectorCreator { SetProbability = 0.5 }
        };

    public static TheoryData<string> Names => new(Creators.Keys);

    protected override BoolVectorSearchSpace SearchSpace { get; } = new(4);
    protected override FuncProblem<BoolVector, BoolVectorSearchSpace> Problem => FuncProblem.Create((BoolVector _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<BoolVector> Members => Gen.Bool.Array[4].Select(values => BoolVector.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Creation, BoolVector>>> Implementations => Creators;
}

public sealed class PermutationCreatorContractTests
    : CreatorContractTests<Permutation, PermutationSearchSpace, FuncProblem<Permutation, PermutationSearchSpace>>
{
    private static readonly IReadOnlyDictionary<string, Func<IOperator<Creation, Permutation>>> Creators =
        new Dictionary<string, Func<IOperator<Creation, Permutation>>>
        {
            ["RandomPermutation"] = () => new RandomPermutationCreator(),
            ["PredefinedPermutation"] = () => new PredefinedPermutationCreator([Permutation.Range(4)])
        };

    public static TheoryData<string> Names => new(Creators.Keys);

    protected override PermutationSearchSpace SearchSpace { get; } = new(4);
    protected override FuncProblem<Permutation, PermutationSearchSpace> Problem => FuncProblem.Create((Permutation _) => 0.0, SearchSpace, SingleObjective.Minimize);
    protected override Gen<Permutation> Members => Gen.Shuffle(Enumerable.Range(0, 4).ToList()).Select(values => Permutation.Create(values));
    protected override IReadOnlyDictionary<string, Func<IOperator<Creation, Permutation>>> Implementations => Creators;
}
