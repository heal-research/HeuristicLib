using HEAL.HeuristicLib.Decoding;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Experiments;
using HEAL.HeuristicLib.IntegerVectors;
using HEAL.HeuristicLib.Permutations;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.RealVectors;
using UniformDistributedCreator = HEAL.HeuristicLib.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes;

// A decoder that needs problem data. In a job shop, the operations of a job run in order, each on its machine, and a
// machine runs one operation at a time. A genetic algorithm searches the order in which operations are scheduled, and a
// schedule builder turns an order into start times, which needs the jobs, machines and durations of the instance.
public sealed class DecoderProblemDataSpecs(ITestOutputHelper output)
{
    // The makespans 11 and 9 are the optima over all orders of the eight and six operations.
    private static readonly JobShopInstance ThreeJobs = new(
    [
        new(Job: 0, Machine: 0, Duration: 3), new(Job: 0, Machine: 1, Duration: 2), new(Job: 0, Machine: 2, Duration: 2),
        new(Job: 1, Machine: 0, Duration: 2), new(Job: 1, Machine: 2, Duration: 1), new(Job: 1, Machine: 1, Duration: 4),
        new(Job: 2, Machine: 1, Duration: 4), new(Job: 2, Machine: 2, Duration: 3)
    ]);

    private static readonly JobShopInstance TwoJobs = new(
    [
        new(Job: 0, Machine: 0, Duration: 2), new(Job: 0, Machine: 1, Duration: 3), new(Job: 0, Machine: 2, Duration: 2),
        new(Job: 1, Machine: 1, Duration: 4), new(Job: 1, Machine: 0, Duration: 1), new(Job: 1, Machine: 2, Duration: 2)
    ]);

    // The decoder reads the instance from the problem, so one decoder and one algorithm serve several instances.
    [Fact]
    public void ScheduleBuilder_ReadsTheInstanceFromTheProblem()
    {
        var scheduleBuilder = new ScheduleBuilder();
        var threeJobs = new JobShopProblem(ThreeJobs).DecodedBy(scheduleBuilder);
        var twoJobs = new JobShopProblem(TwoJobs).DecodedBy(scheduleBuilder);
        var algorithm = GeneticAlgorithm.For(threeJobs, populationSize: 30, maximumGenerations: 20);

        var results = algorithm.Repeat(1)
            .CreateRun([threeJobs, twoJobs], RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken)
            .Complete();

        foreach (var (trial, state) in results)
        {
            var best = state.Population.EvaluatedCandidates.MinBy(candidate => candidate.ObjectiveVector[0])!;
            var startTimes = trial.Problem.Decode(best.Candidate);
            output.WriteLine($"makespan {best.ObjectiveVector[0]}, start times {startTimes}");
            trial.Problem.Problem.Instance.IsFeasible(startTimes).ShouldBeTrue();
        }

        results.Select(result => result.State.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0])).ShouldBe([11, 9]);
    }

    // A decoded problem can be decoded again: random keys give the order, and the schedule builder the start times.
    [Fact]
    public void ScheduleBuilder_ChainsWithRandomKeys()
    {
        var orders = new JobShopProblem(ThreeJobs).DecodedBy(new ScheduleBuilder());
        var keys = orders.DecodedBy(RandomKeys.Instance);
        var algorithm = GeneticAlgorithm.Create(new UniformDistributedCreator(), new UniformArithmeticCrossover(), new GaussianMutator(0.2, 0.1), populationSize: 30, maximumGenerations: 20);

        var state = algorithm.RunToCompletion(keys, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);

        var best = state.Population.EvaluatedCandidates.MinBy(candidate => candidate.ObjectiveVector[0])!;
        var startTimes = orders.Decode(keys.Decode(best.Candidate));
        best.ObjectiveVector[0].ShouldBe(11);
        orders.Problem.Instance.Makespan(startTimes).ShouldBe(11);
    }

    // The evaluator inside a decoding evaluator can require the concrete problem behind the decoded one.
    [Fact]
    public void DecodingEvaluator_AcceptsAnEvaluatorOfTheConcreteProblem()
    {
        var problem = new JobShopProblem(ThreeJobs).DecodedBy(new ScheduleBuilder());
        var algorithm = GeneticAlgorithm.For(problem, populationSize: 30, maximumGenerations: 20,
            evaluator: DecodingEvaluator.For(problem, new ProblemEvaluator<IntegerVector, IntegerVectorSearchSpace, JobShopProblem>()));

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(1), cancellationToken: TestContext.Current.CancellationToken);

        state.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]).ShouldBe(11);
    }

    private sealed record JobShopOperation(int Job, int Machine, int Duration);

    // The operations of a job are listed in the order they run in.
    private sealed record JobShopInstance(ValueArray<JobShopOperation> Operations)
    {
        public int TotalDuration => Operations.Sum(operation => operation.Duration);

        // Each element of the order starts the next operation of the element's job as early as possible, so every order gives
        // a feasible schedule.
        public IntegerVector BuildSchedule(Permutation order)
        {
            var startTimes = new int[Operations.Count];
            var waiting = Operations.Index().GroupBy(entry => entry.Item.Job).ToDictionary(job => job.Key, job => new Queue<int>(job.Select(entry => entry.Index)));
            var jobReady = new Dictionary<int, int>();
            var machineReady = new Dictionary<int, int>();
            foreach (var element in order)
            {
                var next = waiting[Operations[element].Job].Dequeue();
                var operation = Operations[next];
                startTimes[next] = Math.Max(jobReady.GetValueOrDefault(operation.Job), machineReady.GetValueOrDefault(operation.Machine));
                jobReady[operation.Job] = machineReady[operation.Machine] = startTimes[next] + operation.Duration;
            }

            return [.. startTimes];
        }

        public int Makespan(IntegerVector startTimes)
        {
            return Operations.Index().Max(entry => startTimes[entry.Index] + entry.Item.Duration);
        }

        public bool IsFeasible(IntegerVector startTimes)
        {
            return startTimes.Count == Operations.Count
                && startTimes.All(start => start >= 0)
                && Operations.Index().All(first => Operations.Index().Skip(first.Index + 1).All(second => AreCompatible(first, second)));

            bool AreCompatible((int Index, JobShopOperation Item) first, (int Index, JobShopOperation Item) second)
            {
                var firstEndsBefore = startTimes[first.Index] + first.Item.Duration <= startTimes[second.Index];
                var secondEndsBefore = startTimes[second.Index] + second.Item.Duration <= startTimes[first.Index];
                return first.Item.Job == second.Item.Job ? firstEndsBefore
                    : first.Item.Machine != second.Item.Machine || firstEndsBefore || secondEndsBefore;
            }
        }
    }

    // Its search space says only how many start times there are and how late they can be.
    private sealed class JobShopProblem(JobShopInstance instance)
        : SingleSolutionProblem<JobShopProblem, IntegerVector, IntegerVectorSearchSpace>(SingleObjective.Minimize, new IntegerVectorSearchSpace(instance.Operations.Count, 0, instance.TotalDuration))
    {
        public JobShopInstance Instance => instance;

        public override ObjectiveVector Evaluate(IntegerVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return instance.IsFeasible(candidate) ? instance.Makespan(candidate) : double.PositiveInfinity;
        }
    }

    private sealed record ScheduleBuilder : IDecoder<Permutation, PermutationSearchSpace, IntegerVector, IntegerVectorSearchSpace, JobShopProblem>
    {
        public PermutationSearchSpace DeriveSearchSpace(IntegerVectorSearchSpace searchSpace) => new(searchSpace.Length);

        public IntegerVector Decode(Permutation genotype, JobShopProblem problem) => problem.Instance.BuildSchedule(genotype);
    }
}
