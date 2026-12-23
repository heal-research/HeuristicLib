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
    // Results, next RNG draw and child-batch order. Seed 7 routes every item to the second child, which receives the
    // call's generator. Seed 42 routes the items to both children, which each receive their own fork.
    [Theory]
    [InlineData("creation7", "643,228,832,299,596,813,725,913,892,778,268,1003;next=342870649;calls=200:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("crossover7", "643,228,832,299,596,813,725,913,892,778,268,1003;next=342870649;calls=200:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("mutation7", "643,228,832,299,596,813,725,913,892,778,268,1003;next=342870649;calls=200:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("refinement7", "643,228,832,299,596,813,725,913,892,778,268,1003;next=342870649;calls=200:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("selection7", "1022,828,938,781,1151,748,1035,867,1092,746,1137,654;next=60083163;calls=200:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("replacement7", "1022,828,938,781,1151,748,1035,867,1092,746,1137,654;next=60083163;calls=200:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("creation42", "788,447,913,671,1051,896,166,280,545,786,623,267;next=2142318003;calls=100:0,1,2/200:0,1,2,3,4,5,6,7,8")]
    [InlineData("crossover42", "788,448,914,672,1054,898,170,283,548,789,626,270;next=2142318003;calls=100:0,4,6/200:1,2,3,5,7,8,9,10,11")]
    [InlineData("mutation42", "788,448,914,672,1054,898,170,283,548,789,626,270;next=2142318003;calls=100:0,4,6/200:1,2,3,5,7,8,9,10,11")]
    [InlineData("refinement42", "788,448,914,672,1054,898,170,283,548,789,626,270;next=2142318003;calls=100:0,4,6/200:1,2,3,5,7,8,9,10,11")]
    [InlineData("selection42", "629,597,532,213,1041,133,1012,1054,417,490,721,1108;next=495788809;calls=100:0,1,2,3,4,5,6,7,8,9,10,11")]
    [InlineData("replacement42", "629,597,532,213,1041,133,1012,1054,417,490,721,1108;next=495788809;calls=100:0,1,2,3,4,5,6,7,8,9,10,11")]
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
            Save("creation", scope.Resolve(ChoosePerItemOperator.Create([new Creator(100, log.Add), new Creator(200, log.Add)], [1.0, 3.0]))
                .Create(12, random));
            random = RandomNumberGenerator.Create(seed);
            log.Clear();
            Save("crossover", scope.Resolve(ChoosePerItemOperator.Create([new DrawingCross(100, log.Add), new DrawingCross(200, log.Add)], [1.0, 3.0]))
                .Cross(parents, random));
            random = RandomNumberGenerator.Create(seed);
            log.Clear();
            Save("mutation", scope.Resolve(ChoosePerItemOperator.Create([new DrawingMutate(100, log.Add), new DrawingMutate(200, log.Add)], [1.0, 3.0]))
                .Mutate(inputs, random));
            random = RandomNumberGenerator.Create(seed);
            log.Clear();
            Save("refinement", scope.Resolve(ChoosePerItemOperator.Create([new DrawingRefine(100, log.Add), new DrawingRefine(200, log.Add)], [1.0, 3.0]))
                .Refine(inputs, random));
            random = RandomNumberGenerator.Create(seed);
            log.Clear();
            Save("selection", scope.Resolve(ChoosePerInvocationOperator.Create<Selection, int>([new DrawingSelect(100, log.Add), new DrawingSelect(200, log.Add)], [1.0, 3.0]))
                .Select(population, 12, random).Select(x => x.Candidate));
            random = RandomNumberGenerator.Create(seed);
            log.Clear();
            Save("replacement", scope.Resolve(ChoosePerInvocationOperator.Create<Replacement, int>([new DrawingReplace(100, log.Add), new DrawingReplace(200, log.Add)], [1.0, 3.0]))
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

