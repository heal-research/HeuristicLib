using System.Diagnostics.CodeAnalysis;
using CsCheck;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Operators.Crossovers;

// Batch, repeatability, declared-invariant and membership rules shared by crossovers.
[SuppressMessage("Usage", "xUnit1015", Justification = "Each concrete encoding fixture supplies Names; xUnit resolves MemberData on the runtime test class.")]
public abstract class CrossoverContractTests<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    protected abstract TSearchSpace SearchSpace { get; }
    protected abstract TProblem Problem { get; }
    protected abstract Gen<TCandidate> Members { get; }
    private Gen<Parents<TCandidate>> Pairs => Members.Array[2].Select(parents => Parents.From(parents[0], parents[1]));
    protected abstract IReadOnlyDictionary<string, Func<IOperator<Crossover, TCandidate>>> Implementations { get; }
    protected abstract IReadOnlySet<string> IdempotentImplementations { get; }
    protected virtual IReadOnlyDictionary<Type, string> GuardExemptions => new Dictionary<Type, string>();
    protected virtual IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions =>
        new Dictionary<(string, string), string>();

    // Names is static on each concrete fixture; xUnit v3 looks it up on the runtime test class.
    // Abstract classes are not test cases, so they cannot supply the encoding's MemberData themselves.
    // pair counts: empty batch, one pair and several pairs.
    [Theory]
    [MemberData("Names")]
    public void Batch_ReturnsOneChildPerPair(string name)
    {
        ExemptIfDeclared(nameof(Batch_ReturnsOneChildPerPair), name);
        Should.NotThrow(() => Members.Array[2].Sample(parents =>
        {
            foreach (var count in new[] { 0, 1, 3 })
                Run(name, Enumerable.Repeat(Parents.From(parents[0], parents[1]), count).ToArray(), 42).Count.ShouldBe(count);
        }, iter: 20));
    }

    [Theory]
    [MemberData("Names")]
    public void SameSeed_ReproducesResults(string name)
    {
        ExemptIfDeclared(nameof(SameSeed_ReproducesResults), name);
        Should.NotThrow(() => Gen.Int.SelectMany(seed => Pairs.Array[3].Select(parents => (seed, parents))).Sample(sample =>
            Run(name, sample.parents, sample.seed).ShouldBe(Run(name, sample.parents, sample.seed)), iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void DeclaredInvariants_HoldAfterCrossover(string name)
    {
        ExemptIfDeclared(nameof(DeclaredInvariants_HoldAfterCrossover), name);
        var configuration = Implementations[name]();
        var executor = ResolutionScope.Create().For<TCandidate, TSearchSpace, TProblem>(Problem).Resolve(configuration);
        Should.NotThrow(() => Pairs.Sample(pair =>
            OperatorContractVerification.Verify(configuration, SearchSpace, [pair.Parent1],
                parent => executor.Cross([Parents.From(parent, pair.Parent2)], RandomNumberGenerator.Create(42)).Single()).ShouldBeEmpty(), iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void Results_AreSearchSpaceMembers(string name)
    {
        ExemptIfDeclared(nameof(Results_AreSearchSpaceMembers), name);
        Should.NotThrow(() => Gen.Int.SelectMany(seed => Pairs.Array[3].Select(parents => (seed, parents))).Sample(sample =>
        {
            foreach (var result in Run(name, sample.parents, sample.seed))
                SearchSpace.Contains(result).ShouldBeTrue();
        }, iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void EqualParents_ReproduceTheParentWhereDeclared(string name)
    {
        ExemptIfDeclared(nameof(EqualParents_ReproduceTheParentWhereDeclared), name);
        if (!IdempotentImplementations.Contains(name))
            Assert.Skip("Not declared idempotent: preserves tour edges rather than the permutation's starting position or orientation.");
        Should.NotThrow(() => Gen.Int.SelectMany(seed => Members.Select(parent => (seed, parent))).Sample(sample =>
            Run(name, [Parents.From(sample.parent, sample.parent)], sample.seed).Single().ShouldBe(sample.parent), iter: 50));
    }

    [Fact]
    public void EveryEncodingCrossover_IsListedOrExempted()
    {
        OperatorContractGuard.AssertListed<Crossover, TCandidate>(
            static name => name.StartsWith("HEAL.HeuristicLib.Encodings.", StringComparison.Ordinal),
            Implementations.Values.Select(create => create().GetType()), GuardExemptions);
    }

    private IReadOnlyList<TCandidate> Run(string name, IReadOnlyList<Parents<TCandidate>> parents, int seed)
    {
        return ResolutionScope.Create().For<TCandidate, TSearchSpace, TProblem>(Problem).Resolve(Implementations[name]())
            .Cross(parents, RandomNumberGenerator.Create(seed));
    }

    private void ExemptIfDeclared(string fact, string name)
    {
        if (FactExemptions.TryGetValue((fact, name), out var reason))
            Assert.Skip(reason);
    }
}
