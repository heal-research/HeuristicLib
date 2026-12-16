using System.Diagnostics.CodeAnalysis;
using CsCheck;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.TestSupport;

namespace HEAL.HeuristicLib.Tests.Operators.Selectors;

[SuppressMessage("Usage", "xUnit1015", Justification = "Each concrete fixture supplies Names; xUnit resolves MemberData on the runtime test class.")]
public abstract class SelectorContractTests<TCandidate, TSearchSpace, TProblem>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : class, IProblem<TCandidate, TSearchSpace>
{
    protected abstract TProblem CreateProblem(ObjectiveDirections objective);
    protected abstract Gen<EvaluatedCandidate<TCandidate>[]> Populations { get; }
    protected abstract IReadOnlyDictionary<string, Func<IOperator<Selection, TCandidate>>> Implementations { get; }
    protected abstract IReadOnlySet<string> OrderBasedImplementations { get; }
    protected virtual IReadOnlyDictionary<string, string> PopulationCountLimits => new Dictionary<string, string>();
    protected virtual IReadOnlyDictionary<Type, string> GuardExemptions => new Dictionary<Type, string>();
    protected virtual IReadOnlyDictionary<(string Fact, string Implementation), string> FactExemptions =>
        new Dictionary<(string, string), string>();

    // Counts above the population size are capped by selectors without replacement.
    [Theory]
    [MemberData("Names")]
    public void Request_ReturnsRequestedCount(string name)
    {
        ExemptIfDeclared(nameof(Request_ReturnsRequestedCount), name);
        var population = Populations.Generate(new PCG(stream: 1, seed: 42), null, out _);
        var size = population.Length;
        foreach (var count in new[] { 0, 1, size - 1, size }.Distinct())
            Run(name, population, SingleObjective.Minimize, count, 42).Count.ShouldBe(count);

        var expected = PopulationCountLimits.ContainsKey(name) ? size : size + 1;
        Run(name, population, SingleObjective.Minimize, size + 1, 42).Count.ShouldBe(expected);
    }

    [Theory]
    [MemberData("Names")]
    public void Selections_ArePopulationMembers(string name)
    {
        ExemptIfDeclared(nameof(Selections_ArePopulationMembers), name);
        Should.NotThrow(() => Gen.Int.SelectMany(seed => Populations.Select(population => (seed, population))).Sample(sample =>
        {
            foreach (var count in new[] { 1, sample.population.Length })
                foreach (var selected in Run(name, sample.population, SingleObjective.Minimize, count, sample.seed))
                    sample.population.ShouldContain(selected);
        }, iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void SameSeed_ReproducesSelections(string name)
    {
        ExemptIfDeclared(nameof(SameSeed_ReproducesSelections), name);
        var population = Populations.Generate(new PCG(stream: 1, seed: 42), null, out _);
        Run(name, population, SingleObjective.Minimize, population.Length, 42)
            .ShouldBe(Run(name, population, SingleObjective.Minimize, population.Length, 42));
    }

    [Theory]
    [MemberData("Names")]
    public void IncreasingTransform_PreservesOrderBasedSelections(string name)
    {
        ExemptIfDeclared(nameof(IncreasingTransform_PreservesOrderBasedSelections), name);
        RequireOrderBased(name);
        Should.NotThrow(() => Gen.Int.SelectMany(seed => Populations.Select(population => (seed, population))).Sample(sample =>
        {
            var transformed = Transform(sample.population, value => value * value * value + value);
            Run(name, sample.population, SingleObjective.Minimize, 2, sample.seed).Select(selected => selected.Candidate)
                .ShouldBe(Run(name, transformed, SingleObjective.Minimize, 2, sample.seed).Select(selected => selected.Candidate));
        }, iter: 50));
    }

    [Theory]
    [MemberData("Names")]
    public void NegationAndDirectionReversal_PreserveOrderBasedSelections(string name)
    {
        ExemptIfDeclared(nameof(NegationAndDirectionReversal_PreserveOrderBasedSelections), name);
        RequireOrderBased(name);
        Should.NotThrow(() => Gen.Int.SelectMany(seed => Populations.Select(population => (seed, population))).Sample(sample =>
        {
            var negated = Transform(sample.population, value => -value);
            Run(name, sample.population, SingleObjective.Minimize, 2, sample.seed).Select(selected => selected.Candidate)
                .ShouldBe(Run(name, negated, SingleObjective.Maximize, 2, sample.seed).Select(selected => selected.Candidate));
        }, iter: 50));
    }

    // Selectors share the Operators namespace. Compositions with no declared selection role have their own tests.
    [Fact]
    public void EverySelector_IsListedOrExempted()
    {
        OperatorContractGuard.AssertListed<Selection, TCandidate>(
            static name => name == "HEAL.HeuristicLib.Operators",
            Implementations.Values.Select(create => create().GetType()), GuardExemptions);
    }

    private IReadOnlyList<EvaluatedCandidate<TCandidate>> Run(string name, IReadOnlyList<EvaluatedCandidate<TCandidate>> population, ObjectiveDirections objective, int count, int seed)
    {
        return ResolutionScope.Create().For<TCandidate, TSearchSpace, TProblem>(CreateProblem(objective)).Resolve(Implementations[name]())
            .Select(population, count, RandomNumberGenerator.Create(seed));
    }

    private static EvaluatedCandidate<TCandidate>[] Transform(IEnumerable<EvaluatedCandidate<TCandidate>> population, Func<double, double> transform)
    {
        return population.Select(member => EvaluatedCandidate.From(member.Candidate, new ObjectiveVector(transform(member.ObjectiveVector[0])))).ToArray();
    }

    private void RequireOrderBased(string name)
    {
        if (!OrderBasedImplementations.Contains(name))
            Assert.Skip("Proportional selection uses objective magnitudes rather than only their order.");
    }

    private void ExemptIfDeclared(string fact, string name)
    {
        if (FactExemptions.TryGetValue((fact, name), out var reason))
            Assert.Skip(reason);
    }
}
