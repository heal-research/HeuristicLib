using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Crossovers;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Operators.Replacers;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Tests.Operators;

public sealed class RoutedOperatorBaselineTests
{
    // Results, next RNG draw and child-batch order, recaptured with the PCG64-DXSM default engine after the routing
    // migration preserved them.
    [Theory]
    [InlineData("creation7", "1097,302,644,1003,843,668,779,247,999,944,411,845;next=1041415731;calls=100:0,1,2,3/200:0,1,2,3,4,5,6,7")]
    [InlineData("crossover7", "1097,303,645,1004,844,669,780,248,1000,952,419,853;next=1041415731;calls=100:1,9,10,11/200:0,2,3,4,5,6,7,8")]
    [InlineData("mutation7", "1097,303,645,1004,844,669,780,248,1000,952,419,853;next=1041415731;calls=100:1,9,10,11/200:0,2,3,4,5,6,7,8")]
    [InlineData("refinement7", "1097,303,645,1004,844,669,780,248,1000,952,419,853;next=1041415731;calls=100:1,9,10,11/200:0,2,3,4,5,6,7,8")]
    [InlineData("selection7", "260,1179,1009,1076,753,562,573,585,241,401,428,413;next=1811066558;calls=200:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("replacement7", "260,1179,1009,1076,753,562,573,585,241,401,428,413;next=1811066558;calls=200:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("creation42", "912,973,982,834,781,1098,1093,901,441,302,631,454;next=663132714;calls=100:0,1,2,3/200:0,1,2,3,4,5,6,7")]
    [InlineData("crossover42", "912,973,982,837,782,1099,1094,907,443,309,638,458;next=663132714;calls=100:3,7,9,10/200:0,1,2,4,5,6,8,11")]
    [InlineData("mutation42", "912,973,982,837,782,1099,1094,907,443,309,638,458;next=663132714;calls=100:3,7,9,10/200:0,1,2,4,5,6,8,11")]
    [InlineData("refinement42", "912,973,982,837,782,1099,1094,907,443,309,638,458;next=663132714;calls=100:3,7,9,10/200:0,1,2,4,5,6,8,11")]
    [InlineData("selection42", "1024,454,372,996,675,593,396,457,363,378,578,945;next=1719258407;calls=200:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("replacement42", "1024,454,372,996,675,593,396,457,363,378,578,945;next=1719258407;calls=200:0,1,2,3,4,5,6,7,8,9,10,11")]
    public void RoutedOperations_PreserveSeededBehavior(string scenario, string baseline) =>
        Snapshots[scenario].ShouldBe(baseline);

    private static readonly Dictionary<string, string> Snapshots = Capture();

    private static Dictionary<string, string> Capture()
    {
        var problem = FuncProblem.Create((int x) => x, new Space(), SingleObjective.Minimize);
        var scope = ResolutionScope.Create().For<int, Space, IProblem<int, Space>>(problem);
        int[] inputs = Enumerable.Range(0, 12).ToArray();
        var population = inputs.Select(x => new EvaluatedCandidate<int>(x, new ObjectiveVector(x))).ToArray();
        var parents = inputs.Select(x => Parents.From(x, x + 1000)).ToArray();
        Dictionary<string, string> snapshots = [];
        foreach (var seed in new[] { 7, 42 })
        {
            var log = new List<string>();
            var random = RandomNumberGenerator.Create(seed);
            void Save(string role, IEnumerable<int> values) => snapshots.Add(role + seed,
                string.Join(",", values) + ";next=" + random.NextInt(int.MaxValue) + ";calls=" + string.Join("/", log));
            Save("creation", scope.Resolve(ChoosePerItem.Create([new Creator(100, log.Add), new Creator(200, log.Add)], [1.0, 3.0]))
                .Create(12, random));
            random = RandomNumberGenerator.Create(seed);
            log.Clear();
            Save("crossover", scope.Resolve(ChoosePerItem.Create([new DrawingCross(100, log.Add), new DrawingCross(200, log.Add)], [1.0, 3.0]))
                .Cross(parents, random));
            random = RandomNumberGenerator.Create(seed);
            log.Clear();
            Save("mutation", scope.Resolve(ChoosePerItem.Create([new DrawingMutate(100, log.Add), new DrawingMutate(200, log.Add)], [1.0, 3.0]))
                .Mutate(inputs, random));
            random = RandomNumberGenerator.Create(seed);
            log.Clear();
            Save("refinement", scope.Resolve(ChoosePerItem.Create([new DrawingRefine(100, log.Add), new DrawingRefine(200, log.Add)], [1.0, 3.0]))
                .Refine(inputs, random));
            random = RandomNumberGenerator.Create(seed);
            log.Clear();
            Save("selection", scope.Resolve(ChoosePerInvocation.Create<Selection, int>([new DrawingSelect(100, log.Add), new DrawingSelect(200, log.Add)], [1.0, 3.0]))
                .Select(population, 12, random).Select(x => x.Candidate));
            random = RandomNumberGenerator.Create(seed);
            log.Clear();
            Save("replacement", scope.Resolve(ChoosePerInvocation.Create<Replacement, int>([new DrawingReplace(100, log.Add), new DrawingReplace(200, log.Add)], [1.0, 3.0]))
                .Replace(population, population, 12, random).Select(x => x.Candidate));
        }
        return snapshots;
    }

    private static int[] Apply(IEnumerable<int> values, int offset, Action<string> log, IRandomNumberGenerator random)
    {
        var batch = values.ToArray();
        log(offset + ":" + string.Join(",", batch));
        return batch.Select(x => x + offset + random.NextInt(1000)).ToArray();
    }

    private sealed class Space : ISearchSpace<int> { public bool Contains(int candidate) => true; }
    private sealed record Creator(int Offset, Action<string> Log) : StatelessCreator<int>
    {
        public override IReadOnlyList<int> Create(int count, IRandomNumberGenerator random) => Apply(Enumerable.Range(0, count), Offset, Log, random);
    }
    private sealed record DrawingCross(int Offset, Action<string> Log) : StatelessCrossover<int>
    {
        public override IReadOnlyList<int> Cross(IReadOnlyList<Parents<int>> parents, IRandomNumberGenerator random) => Apply(parents.Select(x => x.Parent1), Offset, Log, random);
    }
    private sealed record DrawingMutate(int Offset, Action<string> Log) : StatelessMutator<int>
    {
        public override IReadOnlyList<int> Mutate(IReadOnlyList<int> parents, IRandomNumberGenerator random) => Apply(parents, Offset, Log, random);
    }
    private sealed record DrawingRefine(int Offset, Action<string> Log) : StatelessRefiner<int>
    {
        public override IReadOnlyList<int> Refine(IReadOnlyList<int> candidates, IRandomNumberGenerator random) => Apply(candidates, Offset, Log, random);
    }
    private sealed record DrawingSelect(int Offset, Action<string> Log) : StatelessSelector<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Select(IReadOnlyList<EvaluatedCandidate<int>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            Apply(population.Take(count).Select(x => x.Candidate), Offset, Log, random).Select(x => new EvaluatedCandidate<int>(x, new ObjectiveVector(x))).ToArray();
    }
    private sealed record DrawingReplace(int Offset, Action<string> Log) : StatelessReplacer<int>
    {
        public override IReadOnlyList<EvaluatedCandidate<int>> Replace(IReadOnlyList<EvaluatedCandidate<int>> previousPopulation, IReadOnlyList<EvaluatedCandidate<int>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random) =>
            Apply(offspringPopulation.Take(count).Select(x => x.Candidate), Offset, Log, random).Select(x => new EvaluatedCandidate<int>(x, new ObjectiveVector(x))).ToArray();
    }
}

