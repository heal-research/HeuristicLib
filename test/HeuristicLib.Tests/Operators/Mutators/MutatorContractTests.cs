using System.Diagnostics.CodeAnalysis;
using CsCheck;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Operators.Mutators;

// Batch, repeatability, declared-invariant and membership rules shared by mutators.
[SuppressMessage("Usage", "xUnit1015", Justification = "Each concrete encoding fixture supplies Names; xUnit resolves MemberData on the runtime test class.")]
public abstract class MutatorContractTests<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    protected abstract TSearchSpace SearchSpace { get; }
    protected abstract TProblem Problem { get; }
    protected abstract Gen<TCandidate> Members { get; }
    protected abstract IReadOnlyDictionary<string, Func<IOperator<Mutation, TCandidate>>> Implementations { get; }
    protected virtual IReadOnlyDictionary<Type, string> GuardExemptions => new Dictionary<Type, string>();
    protected virtual IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions =>
        new Dictionary<(string, string), string>();

    // M5 is omitted: all candidates in this trial are immutable vectors.
    // Names is static on each concrete fixture; xUnit v3 looks it up on the runtime test class.
    // Abstract classes are not test cases, so they cannot supply the encoding's MemberData themselves.
    [Theory]
    [MemberData("Names")]
    public void Batch_ReturnsOneResultPerParent(string name)
    {
        ExemptIfDeclared(nameof(Batch_ReturnsOneResultPerParent), name);
        Should.NotThrow(() => Members.Sample(parent =>
        {
            foreach (var count in new[] { 0, 1, 3 })
                Run(name, Enumerable.Repeat(parent, count).ToArray(), 42).Count.ShouldBe(count);
        }, iter: 20));
    }

    [Theory]
    [MemberData("Names")]
    public void SameSeed_ReproducesResults(string name)
    {
        ExemptIfDeclared(nameof(SameSeed_ReproducesResults), name);
        Should.NotThrow(() => Gen.Int.SelectMany(seed => Members.Array[3].Select(parents => (seed, parents))).Sample(sample =>
            Run(name, sample.parents, sample.seed).ShouldBe(Run(name, sample.parents, sample.seed)), iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void DeclaredInvariants_HoldAfterMutation(string name)
    {
        ExemptIfDeclared(nameof(DeclaredInvariants_HoldAfterMutation), name);
        var configuration = Implementations[name]();
        var executor = ResolutionScope.Create().For<TCandidate, TSearchSpace, TProblem>(Problem).Resolve(configuration);
        Should.NotThrow(() => Members.Array[3].Sample(parents =>
            OperatorContractVerification.Verify(configuration, SearchSpace, parents,
                parent => executor.Mutate([parent], RandomNumberGenerator.Create(42)).Single()).ShouldBeEmpty(), iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void Results_AreSearchSpaceMembers(string name)
    {
        ExemptIfDeclared(nameof(Results_AreSearchSpaceMembers), name);
        Should.NotThrow(() => Gen.Int.SelectMany(seed => Members.Array[3].Select(parents => (seed, parents))).Sample(sample =>
        {
            foreach (var result in Run(name, sample.parents, sample.seed))
                SearchSpace.Contains(result).ShouldBeTrue();
        }, iter: 50));
    }

    [Fact]
    public void EveryEncodingMutator_IsListedOrExempted()
    {
        OperatorContractGuard.AssertListed<Mutation, TCandidate>(
            static name => name.StartsWith("HEAL.HeuristicLib.Encodings.", StringComparison.Ordinal),
            Implementations.Values.Select(create => create().GetType()), GuardExemptions);
    }

    private IReadOnlyList<TCandidate> Run(string name, IReadOnlyList<TCandidate> parents, int seed)
    {
        return ResolutionScope.Create().For<TCandidate, TSearchSpace, TProblem>(Problem).Resolve(Implementations[name]())
            .Mutate(parents, RandomNumberGenerator.Create(seed));
    }

    private void ExemptIfDeclared(string fact, string name)
    {
        if (FactExemptions.TryGetValue((fact, name), out var reason))
            Assert.Skip(reason);
    }
}
