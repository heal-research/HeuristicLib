using System.Diagnostics.CodeAnalysis;
using CsCheck;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Operators.Creators;

// Batch, repeatability, declared-invariant and membership rules shared by creators.
[SuppressMessage("Usage", "xUnit1015", Justification = "Each concrete encoding fixture supplies Names; xUnit resolves MemberData on the runtime test class.")]
public abstract class CreatorContractTests<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    protected abstract TSearchSpace SearchSpace { get; }
    protected abstract TProblem Problem { get; }
    protected abstract Gen<TCandidate> Members { get; }
    protected abstract IReadOnlyDictionary<string, Func<IOperator<Creation, TCandidate>>> Implementations { get; }
    protected virtual IReadOnlyDictionary<Type, string> GuardExemptions => new Dictionary<Type, string>();
    protected virtual IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions =>
        new Dictionary<(string, string), string>();

    // Names is static on each concrete fixture; xUnit v3 looks it up on the runtime test class.
    // Abstract classes are not test cases, so they cannot supply the encoding's MemberData themselves.
    // requested counts: no candidates, one candidate and several candidates.
    [Theory]
    [MemberData("Names")]
    public void Batch_ReturnsRequestedCount(string name)
    {
        ExemptIfDeclared(nameof(Batch_ReturnsRequestedCount), name);
        foreach (var count in new[] { 0, 1, 5 })
            Should.NotThrow(() => Gen.Int.Sample(seed => Run(name, count, seed).Count.ShouldBe(count), iter: 20));
    }

    [Theory]
    [MemberData("Names")]
    public void SameSeed_ReproducesResults(string name)
    {
        ExemptIfDeclared(nameof(SameSeed_ReproducesResults), name);
        Should.NotThrow(() => Gen.Int.Sample(seed =>
            Run(name, 5, seed).ShouldBe(Run(name, 5, seed)), iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void Candidates_AreMembersAndSatisfyDeclaredInvariants(string name)
    {
        ExemptIfDeclared(nameof(Candidates_AreMembersAndSatisfyDeclaredInvariants), name);
        var configuration = Implementations[name]();
        var executor = ResolutionScope.Create().For<TCandidate, TSearchSpace, TProblem>(Problem).Resolve(configuration);
        Should.NotThrow(() => Gen.Int.SelectMany(seed => Members.Select(member => (seed, member))).Sample(sample =>
        {
            foreach (var candidate in Run(name, 5, sample.seed))
                SearchSpace.Contains(candidate).ShouldBeTrue();
            OperatorContractVerification.Verify(configuration, SearchSpace, [sample.member],
                _ => executor.Create(1, RandomNumberGenerator.Create(sample.seed)).Single()).ShouldBeEmpty();
        }, iter: 50));
    }

    [Fact]
    public void EveryEncodingCreator_IsListedOrExempted()
    {
        OperatorContractGuard.AssertListed<Creation, TCandidate>(
            static name => name.StartsWith("HEAL.HeuristicLib.Encodings.", StringComparison.Ordinal),
            Implementations.Values.Select(create => create().GetType()), GuardExemptions);
    }

    private IReadOnlyList<TCandidate> Run(string name, int count, int seed)
    {
        return ResolutionScope.Create().For<TCandidate, TSearchSpace, TProblem>(Problem).Resolve(Implementations[name]())
            .Create(count, RandomNumberGenerator.Create(seed));
    }

    private void ExemptIfDeclared(string fact, string name)
    {
        if (FactExemptions.TryGetValue((fact, name), out var reason))
            Assert.Skip(reason);
    }
}
