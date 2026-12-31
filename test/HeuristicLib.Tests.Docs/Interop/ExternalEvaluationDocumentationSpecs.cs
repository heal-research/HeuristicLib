#region external-evaluation-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.RealVectors;
#endregion external-evaluation-imports

namespace HEAL.HeuristicLib.Tests.Docs.Interop;

public sealed class ExternalEvaluationDocumentationSpecs
{
    // Only a defect waits this long.
    private static readonly TimeSpan HangLimit = TimeSpan.FromSeconds(30);

    private static readonly BoundedRealVectorSearchSpace Space = new(length: 3, minimum: -5.0, maximum: 5.0);

    private static readonly GeneticAlgorithm<RealVector> Algorithm = GeneticAlgorithm.Create(
        new UniformDistributedCreator(), new DiscreteCrossover(), new GaussianMutator(positions: 1, mutationStrength: 0.5),
        populationSize: 20, maximumGenerations: 5);

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void AFunctionEvaluatesTheWholeBatchInOneCall()
    {
        #region batch-function
        var problem = FuncProblem.Create(
            (IReadOnlyList<RealVector> candidates) => ScoreAll(candidates),
            encoding: new BoundedRealVectorSearchSpace(length: 3, minimum: -5.0, maximum: 5.0),
            objective: SingleObjective.Minimize);
        #endregion batch-function

        problem.Evaluate([new RealVector(1, 2, 3), new RealVector(0, 0, 0)], RandomNumberGenerator.NoRandom, TestToken)
            .ShouldBe([14.0, 0.0]);
        Algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestToken)
            .Population.EvaluatedCandidates.Count.ShouldBe(20);
    }

    [Fact]
    public async Task TheLimitAndTheOrderOfTheAnswersDoNotChangeTheSearch()
    {
        var client = new FakeSimulationClient(async (request, token) => await Task.Delay((request % 5) * 2, token));
        var cancellationToken = TestToken;

        #region service-run
        // The service takes 8 requests at once.
        var problem = new SimulationProblem(client, new SemaphoreSlim(8), new BoundedRealVectorSearchSpace(3, -5.0, 5.0));

        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new DiscreteCrossover(),
            new GaussianMutator(positions: 1, mutationStrength: 0.5),
            populationSize: 20,
            maximumGenerations: 5);
        var state = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: cancellationToken);
        #endregion service-run

        client.MaximumRunning.ShouldBeInRange(2, 8);
        Scores(state).ShouldBe(await SearchAsync(new SimulationProblem(new FakeSimulationClient(), new SemaphoreSlim(1), Space)));
    }

    [Fact]
    public async Task ACanceledRunCancelsItsRequests()
    {
        using var source = new CancellationTokenSource();
        var client = new FakeSimulationClient((request, token) => request < 30 ? Task.CompletedTask : Task.Delay(Timeout.Infinite, token));
        var problem = new SimulationProblem(client, new SemaphoreSlim(4), Space);
        var run = Algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: source.Token);

        var completion = Task.Run(() => run.CompleteAsync(), TestToken);
        await client.FirstPending.Task.WaitAsync(HangLimit, TestToken);
        await source.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => completion.WaitAsync(HangLimit, TestToken));
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        client.Running.ShouldBe(0);
    }

    [Fact]
    public async Task AFailedRequestEndsTheRunWithItsOwnException()
    {
        var failure = new InvalidOperationException("The simulation diverged.");
        var client = new FakeSimulationClient((request, _) => request == 30 ? Task.FromException(failure) : Task.CompletedTask);
        var problem = new SimulationProblem(client, new SemaphoreSlim(4), Space);
        var run = Algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestToken);

        (await Should.ThrowAsync<InvalidOperationException>(() => run.CompleteAsync())).ShouldBeSameAs(failure);

        run.LifecycleState.ShouldBe(RunLifecycleState.Failed);
        client.Running.ShouldBe(0);
    }

    [Fact]
    public void AFailedCandidateGetsTheWorstValueAndTheOthersKeepTheirs()
    {
        var client = new FakeSimulationClient((request, _) =>
            request == 1 ? Task.FromException(new SimulationFailedException()) : Task.CompletedTask);
        RealVector[] candidates = [new(1, 2, 3), new(0, 0, 0), new(2, 0, 0)];

        var values = new LenientSimulationProblem(client, new SemaphoreSlim(1), Space)
            .Evaluate(candidates, RandomNumberGenerator.Create(seed: 1), TestToken);

        var undisturbed = new SimulationProblem(new FakeSimulationClient(), new SemaphoreSlim(1), Space)
            .Evaluate(candidates, RandomNumberGenerator.Create(seed: 1), TestToken);
        values.ShouldBe([undisturbed[0], double.PositiveInfinity, undisturbed[2]]);
    }

    // The aborted request reports the error of a candidate that cannot be simulated.
    [Fact]
    public void ACanceledRequestGetsNoValue()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        var client = new FakeSimulationClient((_, _) =>
        {
            source.Cancel();
            return Task.FromException(new SimulationFailedException());
        });
        var problem = new LenientSimulationProblem(client, new SemaphoreSlim(1), Space);

        Should.Throw<OperationCanceledException>(() =>
            problem.Evaluate([new RealVector(1, 2, 3)], RandomNumberGenerator.Create(seed: 1), source.Token));

        client.Requests.ShouldBe(1);
    }

    // Every third request is lost, and every seventh does not answer in time.
    [Fact]
    public async Task RepeatedRequestsDoNotChangeTheSearch()
    {
        var client = new FakeSimulationClient((request, token) => (request % 3, request % 7) switch
        {
            (0, _) => Task.FromException(new HttpRequestException("lost")),
            (_, 0) => Task.Delay(Timeout.Infinite, token),
            _ => Task.CompletedTask
        });
        var problem = new PatientSimulationProblem(client, new SemaphoreSlim(1), Space)
        {
            MaximumAttempts = 10,
            TimeLimit = TimeSpan.FromMilliseconds(100),
            Pause = TimeSpan.FromMilliseconds(1)
        };

        var undisturbed = new SimulationProblem(new FakeSimulationClient(), new SemaphoreSlim(1), Space);
        (await SearchAsync(problem)).ShouldBe(await SearchAsync(undisturbed));
    }

    // The first attempt always happens, also when no attempt is allowed.
    [Theory]
    [InlineData(true, 3, 3, typeof(HttpRequestException))]
    [InlineData(true, 0, 1, typeof(HttpRequestException))]
    [InlineData(false, 3, 3, typeof(TimeoutException))]
    [InlineData(false, 0, 1, typeof(TimeoutException))]
    public void ARequestThatStaysWithoutAnswerFailsAfterTheLastAttempt(bool lost, int maximumAttempts, int requests, Type failure)
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        source.CancelAfter(HangLimit);
        var client = new FakeSimulationClient((_, token) => lost
            ? Task.FromException(new HttpRequestException("lost"))
            : Task.Delay(Timeout.Infinite, token));
        var problem = new PatientSimulationProblem(client, new SemaphoreSlim(1), Space)
        {
            MaximumAttempts = maximumAttempts,
            TimeLimit = TimeSpan.FromMilliseconds(20),
            Pause = TimeSpan.FromMilliseconds(1)
        };

        Should.Throw(() => problem.Evaluate([new RealVector(1, 2, 3)], RandomNumberGenerator.Create(seed: 1), source.Token), failure);

        client.Requests.ShouldBe(requests);
    }

    // The pause is far longer than the hang limit, so only the cancellation can end it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ACanceledRunDoesNotWaitForThePauseAfterALostRequestOrATimeLimit(bool lost)
    {
        using var source = new CancellationTokenSource();
        var client = new FakeSimulationClient((_, token) => lost
            ? Task.FromException(new HttpRequestException("lost"))
            : Task.Delay(Timeout.Infinite, token));
        var problem = new PatientSimulationProblem(client, new SemaphoreSlim(1), Space)
        {
            TimeLimit = TimeSpan.FromMilliseconds(20),
            Pause = TimeSpan.FromHours(1)
        };
        var run = Algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: source.Token);

        var completion = Task.Run(() => run.CompleteAsync(), TestToken);
        await client.FirstEnded.Task.WaitAsync(HangLimit, TestToken);
        // A recipe without a pause would send its next request in this time.
        await Task.Delay(100, TestToken);
        completion.IsCompleted.ShouldBeFalse();
        await source.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(() => completion.WaitAsync(HangLimit, TestToken));
        run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
        client.Requests.ShouldBe(1);
    }

    private static async Task<double[]> SearchAsync<TProblem>(TProblem problem)
        where TProblem : Problem<TProblem, RealVector, BoundedRealVectorSearchSpace>
    {
        return Scores(await Algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestToken));
    }

    private static double[] Scores(PopulationState<RealVector> state)
    {
        return [.. state.Population.EvaluatedCandidates.Select(candidate => candidate.ObjectiveVector[0])];
    }

    private static ObjectiveVector[] ScoreAll(IReadOnlyList<RealVector> candidates)
    {
        return [.. candidates.Select(candidate => (ObjectiveVector)candidate.Sum(x => x * x))];
    }

    // A noisy sphere function whose noise depends only on the seed. The behavior receives the number of the request, from zero.
    private sealed class FakeSimulationClient(Func<int, CancellationToken, Task>? behavior = null) : ISimulationClient
    {
        private readonly Lock sync = new();
        private int requests;

        public int Requests => requests;
        public int Running { get; private set; }
        public int MaximumRunning { get; private set; }

        // Completes once a request waits for something.
        public TaskCompletionSource FirstPending { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        // Completes once a request has ended.
        public TaskCompletionSource FirstEnded { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<double> SimulateAsync(RealVector candidate, ulong seed, CancellationToken cancellationToken)
        {
            int request;
            lock (sync)
            {
                request = requests++;
                MaximumRunning = Math.Max(MaximumRunning, ++Running);
            }

            try
            {
                var answer = behavior?.Invoke(request, cancellationToken) ?? Task.CompletedTask;
                if (!answer.IsCompleted)
                    FirstPending.TrySetResult();
                await answer;
                return candidate.Sum(x => x * x) + RandomNumberGenerator.Create(seed).NextDouble();
            }
            finally
            {
                lock (sync)
                    Running--;
                FirstEnded.TrySetResult();
            }
        }
    }
}

#region service-problem
public interface ISimulationClient
{
    Task<double> SimulateAsync(RealVector candidate, ulong seed, CancellationToken cancellationToken);
}

public sealed class SimulationProblem(ISimulationClient client, SemaphoreSlim slots, BoundedRealVectorSearchSpace searchSpace)
    : Problem<SimulationProblem, RealVector, BoundedRealVectorSearchSpace>(SingleObjective.Minimize, searchSpace)
{
    public override IReadOnlyList<ObjectiveVector> Evaluate(
        IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return ConcurrentTasks.Execute(candidates, SimulateAsync, random, slots, cancellationToken);
    }

    private async Task<ObjectiveVector> SimulateAsync(
        RealVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        return await client.SimulateAsync(candidate, random.NextUInt64(), cancellationToken);
    }
}
#endregion service-problem

public sealed class SimulationFailedException : Exception;

public sealed class LenientSimulationProblem(ISimulationClient client, SemaphoreSlim slots, BoundedRealVectorSearchSpace searchSpace)
    : Problem<LenientSimulationProblem, RealVector, BoundedRealVectorSearchSpace>(SingleObjective.Minimize, searchSpace)
{
    public override IReadOnlyList<ObjectiveVector> Evaluate(
        IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return ConcurrentTasks.Execute(candidates, SimulateAsync, random, slots, cancellationToken);
    }

    #region failed-candidate
    private async Task<ObjectiveVector> SimulateAsync(
        RealVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        try
        {
            return await client.SimulateAsync(candidate, random.NextUInt64(), cancellationToken);
        }
        catch (SimulationFailedException) when (!cancellationToken.IsCancellationRequested)
        {
            return Objective.Worst;
        }
    }
    #endregion failed-candidate
}

#region patient-problem
public sealed class PatientSimulationProblem(ISimulationClient client, SemaphoreSlim slots, BoundedRealVectorSearchSpace searchSpace)
    : Problem<PatientSimulationProblem, RealVector, BoundedRealVectorSearchSpace>(SingleObjective.Minimize, searchSpace)
{
    public int MaximumAttempts { get; init; } = 3;
    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromMinutes(1);
    public TimeSpan Pause { get; init; } = TimeSpan.FromSeconds(5);

    public override IReadOnlyList<ObjectiveVector> Evaluate(
        IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return ConcurrentTasks.Execute(candidates, SimulateAsync, random, slots, cancellationToken);
    }

    private async Task<ObjectiveVector> SimulateAsync(
        RealVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken)
    {
        // Every attempt sends the same seed, so a lost answer does not change the search.
        var seed = random.NextUInt64();
        var attempt = 0;
        while (true)
        {
            attempt++;
            using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            limited.CancelAfter(TimeLimit);
            try
            {
                return await client.SimulateAsync(candidate, seed, limited.Token);
            }
            catch (HttpRequestException) when (attempt < MaximumAttempts)
            {
                // The request was lost and is repeated after the pause.
            }
            catch (OperationCanceledException timeout) when (!cancellationToken.IsCancellationRequested)
            {
                if (attempt >= MaximumAttempts)
                    throw new TimeoutException($"No answer within {TimeLimit} in {attempt} attempts.", timeout);
            }

            await Task.Delay(Pause, cancellationToken);
        }
    }
}
#endregion patient-problem
