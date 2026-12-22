using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.SearchSpaces;
using HEAL.HeuristicLib.Tests.Architecture;
using HEAL.HeuristicLib.Tests.TestSupport.Mocks;
using Microsoft.CodeAnalysis;

namespace HEAL.HeuristicLib.Tests.Operators;

public class OperatorStaticMethodGuidelineTests
{
    private static readonly Lazy<IAssemblySymbol> Main =
        new(() => SourceCompilation.CreateMainCompilation(SourceCompilation.FindRepositoryRoot()).Compilation.Assembly);

    [Fact]
    public void TournamentSelector_InstanceAndStaticProduceSameSelection()
    {
        var population = CreateSingleObjectivePopulation();
        var objective = CreateSingleObjective();

        var viaInstance = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, ISearchSpace<int>, DummyProblem<int>>(new(DummySearchSpace<int>.Instance, objective))
            .Resolve(new TournamentSelector<int>(tournamentSize: 3))
            .Select(population, count: 4, RandomNumberGenerator.Create(123));
        var viaStatic = TournamentSelector.Select(population, objective, count: 4, RandomNumberGenerator.Create(123), tournamentSize: 3);

        viaStatic.ShouldBe(viaInstance);
    }

    [Fact]
    public void ParetoCrowdingTournamentSelector_InstanceAndStaticProduceSameSelection()
    {
        IReadOnlyList<EvaluatedCandidate<int>> population = [
            EvaluatedCandidate.From(0, new ObjectiveVector(0.0, 10.0)),
            EvaluatedCandidate.From(1, new ObjectiveVector(10.0, 0.0)),
            EvaluatedCandidate.From(2, new ObjectiveVector(2.0, 9.0)),
            EvaluatedCandidate.From(3, new ObjectiveVector(9.0, 2.0)),
            EvaluatedCandidate.From(4, new ObjectiveVector(5.0, 5.0))
        ];
        var objective = CreateBiObjective();

        var viaInstance = ResolutionScope.Create(TestContext.Current.CancellationToken).For<int, ISearchSpace<int>, DummyProblem<int>>(new(DummySearchSpace<int>.Instance, objective))
            .Resolve(new ParetoCrowdingTournamentSelector<int>(dominateOnEqualities: false) { TournamentSize = 3 })
            .Select(population, count: 4, RandomNumberGenerator.Create(456));
        var viaStatic = ParetoCrowdingTournamentSelector.Select(population, objective, count: 4, RandomNumberGenerator.Create(456), dominateOnEqualities: false, tournamentSize: 3);

        viaStatic.ShouldBe(viaInstance);
    }

    [Fact]
    public void TargetTerminator_StaticMethodMatchesInstanceBehavior()
    {
        var objective = CreateSingleObjective();
        var problem = new DummyProblem<int>(DummySearchSpace<int>.Instance, objective);
        var state = Population.From([
            EvaluatedCandidate.From(1, new ObjectiveVector(2.0)),
            EvaluatedCandidate.From(2, new ObjectiveVector(0.5))
        ]).ToPopulationState();
        var target = new ObjectiveVector(1.0);

        var viaInstance = new TargetTerminator<int>(target).IsTerminalState(state, RandomNumberGenerator.Create(0), DummySearchSpace<int>.Instance, problem);
        var viaCore = TargetTerminator.IsTerminalState(state, problem, target);

        viaCore.ShouldBe(viaInstance);
    }

    [Fact]
    public void RemoveDuplicatesInterceptor_StaticOverloadMatchesInstanceBehavior()
    {
        var state = Population.From<string>([
            EvaluatedCandidate.From("A", new ObjectiveVector(1.0)),
            EvaluatedCandidate.From("a", new ObjectiveVector(2.0)),
            EvaluatedCandidate.From("B", new ObjectiveVector(3.0))
        ]).ToPopulationState();
        var comparer = CaseInsensitiveStringComparer.Instance;

        var viaInstance = new RemoveDuplicatesInterceptor<string, PopulationState<string>>(comparer).Transform(state, previousState: null, RandomNumberGenerator.Create(1));
        var viaStatic = RemoveDuplicatesInterceptor.Transform(state, previousState: null, comparer);

        viaStatic.Population.EvaluatedCandidates.ShouldBe(viaInstance.Population.EvaluatedCandidates);
        viaStatic.Population.EvaluatedCandidates.Select(x => x.Candidate).ShouldBe(["A", "B"]);
    }

    [Fact]
    public void EdgeRecombinationCrossover_StaticMethodProducesPermutation()
    {
        var child = EdgeRecombinationCrossover.Cross(
            new Permutation(0, 1, 2, 3),
            new Permutation(0, 2, 1, 3),
            RandomNumberGenerator.Create(789));

        child.Order().ToArray().ShouldBe([0, 1, 2, 3]);
    }

    [Theory]
    [InlineData(typeof(NormalDistributedCreator))]
    [InlineData(typeof(Encodings.IntegerVectors.NormalDistributedCreator))]
    [InlineData(typeof(BalancedTreeCreator))]
    [InlineData(typeof(BoundedSimulatedBinaryCrossover))]
    [InlineData(typeof(SubtreeCrossover))]
    [InlineData(typeof(TournamentSelector<>))]
    [InlineData(typeof(ParetoCrowdingTournamentSelector<>))]
    [InlineData(typeof(ProportionalSelector<>))]
    [InlineData(typeof(TargetTerminator<>))]
    [InlineData(typeof(RemoveDuplicatesInterceptor<,>))]
    public void ChangedOperatorRecords_ExposeOnlyImmutableConfigurationProperties(Type type)
    {
        var record = Main.Value.GetTypeByMetadataName(type.FullName!).ShouldNotBeNull();

        var mutableProperties = record.GetMembers().OfType<IPropertySymbol>()
            .Where(property => property is { DeclaredAccessibility: Accessibility.Public, IsStatic: false, SetMethod.IsInitOnly: false })
            .Select(property => property.Name);

        mutableProperties.ShouldBeEmpty();
    }

    private static IReadOnlyList<EvaluatedCandidate<int>> CreateSingleObjectivePopulation()
    {
        return [
            EvaluatedCandidate.From(0, new ObjectiveVector(4.0)),
            EvaluatedCandidate.From(1, new ObjectiveVector(2.0)),
            EvaluatedCandidate.From(2, new ObjectiveVector(1.0)),
            EvaluatedCandidate.From(3, new ObjectiveVector(3.0))
        ];
    }

    private static ObjectiveDirections CreateSingleObjective() =>
        new([ObjectiveDirection.Minimize], Comparer<ObjectiveVector>.Create((left, right) => left[0].CompareTo(right[0])));

    private static ObjectiveDirections CreateBiObjective() =>
        new(
        [ObjectiveDirection.Minimize, ObjectiveDirection.Minimize],
        Comparer<ObjectiveVector>.Create((left, right) =>
        {
            var first = left[0].CompareTo(right[0]);
            return first != 0 ? first : left[1].CompareTo(right[1]);
        }));

    private sealed class DummyProblem<TCandidate>(ISearchSpace<TCandidate> searchSpace, ObjectiveDirections objective)
        : IProblem<TCandidate, ISearchSpace<TCandidate>>
    {
        public ISearchSpace<TCandidate> SearchSpace { get; } = searchSpace;
        public ObjectiveDirections Objective { get; } = objective;

        public IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<TCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class CaseInsensitiveStringComparer : IEqualityComparer<string>
    {
        public static readonly CaseInsensitiveStringComparer Instance = new();

        public bool Equals(string? x, string? y) =>
            StringComparer.OrdinalIgnoreCase.Equals(x, y);

        public int GetHashCode(string obj) =>
            StringComparer.OrdinalIgnoreCase.GetHashCode(obj);
    }

}
