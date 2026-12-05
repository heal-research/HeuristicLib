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
    // Captured against 7a8ab072 before the routing migration: results, next RNG draw and child-batch order.
    [Theory]
    [InlineData("creation7", "422,247,741,793,417,503,866,208,1047,541,558,710;next=1033860399;calls=100:0,1,2/200:0,1,2,3,4,5,6,7,8")]
    [InlineData("crossover7", "422,248,742,795,419,506,869,211,1050,544,561,713;next=1033860399;calls=100:0,2,4/200:1,3,5,6,7,8,9,10,11")]
    [InlineData("mutation7", "422,248,742,795,419,506,869,211,1050,544,561,713;next=1033860399;calls=100:0,2,4/200:1,3,5,6,7,8,9,10,11")]
    [InlineData("refinement7", "422,248,742,795,419,506,869,211,1050,544,561,713;next=1033860399;calls=100:0,2,4/200:1,3,5,6,7,8,9,10,11")]
    [InlineData("selection7", "353,259,791,247,1066,1080,394,367,1065,967,574,433;next=1374590944;calls=100:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("replacement7", "353,259,791,247,1066,1080,394,367,1065,967,574,433;next=1374590944;calls=100:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("creation42", "293,203,493,903,227,618,543,670,538,468,325,1162;next=1841821864;calls=100:0,1,2/200:0,1,2,3,4,5,6,7,8")]
    [InlineData("crossover42", "293,204,494,904,230,620,547,673,541,471,328,1165;next=1841821864;calls=100:0,4,6/200:1,2,3,5,7,8,9,10,11")]
    [InlineData("mutation42", "293,204,494,904,230,620,547,673,541,471,328,1165;next=1841821864;calls=100:0,4,6/200:1,2,3,5,7,8,9,10,11")]
    [InlineData("refinement42", "293,204,494,904,230,620,547,673,541,471,328,1165;next=1841821864;calls=100:0,4,6/200:1,2,3,5,7,8,9,10,11")]
    [InlineData("selection42", "643,905,1037,259,849,317,1067,688,735,815,728,304;next=272645059;calls=100:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("replacement42", "643,905,1037,259,849,317,1067,688,735,815,728,304;next=272645059;calls=100:0,1,2,3,4,5,6,7,8,9,10,11")]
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

