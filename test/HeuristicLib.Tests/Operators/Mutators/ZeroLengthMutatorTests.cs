using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using IntegerUniformMutator = HEAL.HeuristicLib.Encodings.IntegerVectors.UniformMutator;
using RealUniformMutator = HEAL.HeuristicLib.Encodings.RealVectors.UniformMutator;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators;

public sealed class ZeroLengthMutatorTests
{
    private static readonly BoundedRealVectorSearchSpace RealSpace = new(0, minimum: 0, maximum: 1);
    private static readonly IntegerVectorSearchSpace IntegerSpace = new(0, IntegerVector.Create(0), IntegerVector.Create(1));

    // Non-finite settings would poison any arithmetic, so a missing early return shows up as a changed candidate or a draw.
    private static readonly Dictionary<string, Action> Cases = new()
    {
        ["Gaussian"] = () => AssertReturnsTheEmptyCandidate(new GaussianMutator(1.0, mutationStrength: double.NaN), RealVector.Create(), RealSpace),
        ["Polynomial"] = () => AssertReturnsTheEmptyCandidate(new PolynomialMutator { Eta = double.NaN }, RealVector.Create(), RealSpace),
        ["RealUniform"] = () => AssertReturnsTheEmptyCandidate(new RealUniformMutator(), RealVector.Create(), RealSpace),
        ["BreederGeneticAlgorithm"] = () => AssertReturnsTheEmptyCandidate(new BreederGeneticAlgorithmMutator(), RealVector.Create(), RealSpace),
        ["NonUniform"] = () => AssertReturnsTheEmptyCandidate(new NonUniformMutator(maximumIterations: 10), RealVector.Create(), RealSpace),
        ["IntegerUniform"] = () => AssertReturnsTheEmptyCandidate(new IntegerUniformMutator(), IntegerVector.Create(), IntegerSpace),
        ["RoundedNormal"] = () => AssertReturnsTheEmptyCandidate(new RoundedNormalMutator { Sigma = double.NaN }, IntegerVector.Create(), IntegerSpace),
        ["RoundedNormalWithEmptySigma"] = () => AssertReturnsTheEmptyCandidate(new RoundedNormalMutator { Sigma = RealVector.Create() }, IntegerVector.Create(), IntegerSpace),
        ["BitFlip"] = () => AssertReturnsTheEmptyCandidate(new BitFlipMutator(), new BoolVector(), new BoolVectorSearchSpace(0))
    };

    public static TheoryData<string> Names => new(Cases.Keys);

    [Theory]
    [MemberData(nameof(Names))]
#pragma warning disable S2699 // each case asserts through AssertReturnsTheEmptyCandidate
    public void EmptyCandidate_IsReturnedWithoutDrawing(string name) => Cases[name]();
#pragma warning restore S2699

    private static void AssertReturnsTheEmptyCandidate<TCandidate, TSearchSpace>(IOperator<Mutation, TCandidate> mutator, TCandidate candidate, TSearchSpace searchSpace)
        where TCandidate : class
        where TSearchSpace : class, ISearchSpace<TCandidate>
    {
        var problem = FuncProblem.Create((TCandidate _) => 0.0, searchSpace, SingleObjective.Minimize);
        var executor = ResolutionScope.Create().For<TCandidate, TSearchSpace, FuncProblem<TCandidate, TSearchSpace>>(problem).Resolve(mutator);

        executor.Mutate([candidate], new ThrowingRandomNumberGenerator()).ShouldHaveSingleItem().ShouldBeSameAs(candidate);
    }

    private sealed class ThrowingRandomNumberGenerator : IRandomNumberGenerator
    {
        public ulong NextUInt64() => throw new InvalidOperationException();

        public IRandomNumberGenerator Fork(ulong forkKey) => this;

        public double NextDouble() => throw new InvalidOperationException();
    }
}
