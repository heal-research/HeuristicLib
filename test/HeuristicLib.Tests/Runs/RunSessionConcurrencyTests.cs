using System.Collections.Concurrent;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;
using HEAL.HeuristicLib.Tests.Experiments.TestSupport;
using static HEAL.HeuristicLib.Tests.Runs.RunSessionTestSupport;

namespace HEAL.HeuristicLib.Tests.Runs;

// Independent callers at the same time. Each test repeats one race and checks what has to hold whoever wins.
public class RunSessionConcurrencyTests
{
    [Fact]
    public async Task AfterAnyMixOfRequests_TheLastStartWinsAndEveryIterationRunsOnce()
    {
        for (var repetition = 0; repetition < 20; repetition++)
        {
            var iterations = 0;
            var session = CreateSession(new SteppingAlgorithm(2_000, BeforeState: () => Interlocked.Increment(ref iterations)));
            await Task.WhenAll(Enumerable.Range(0, 6).Select(caller => Task.Run(() =>
            {
                var random = new System.Random((repetition * 100) + caller);
                for (var request = 0; request < 50; request++)
                    _ = random.Next(2) == 0 ? session.Start() : session.RequestPause();
            })));

            session.Start();

            // A pause that outlives the last start would leave the run paused.
            (await session.WaitForEndAsync()).ShouldBe(new RunStatus(RunLifecycleState.Completed));
            iterations.ShouldBe(2_000);
        }
    }

    [Fact]
    public async Task ObserversThatComeAndGo_NeverSeeAnOlderStateAfterANewerOne()
    {
        var session = CreateSession(new SteppingAlgorithm(10_000));
        var observers = Enumerable.Range(0, 8).Select(observer => Task.Run(async () =>
        {
            var random = new System.Random(observer);
            var last = 0;
            while (!session.Status.HasEnded)
            {
                var remaining = random.Next(1, 20);
                await foreach (var status in session.Follow(TestContext.Current.CancellationToken))
                {
                    // As an observer reads: first the status, then the state, which can only be newer.
                    var step = Step(session.Run.LastState);
                    step.ShouldBeGreaterThanOrEqualTo(status.HasEnded ? 10_000 : last);
                    last = step;
                    if (--remaining == 0)
                        break;
                }
            }
        })).ToList();

        session.Start();

        await Task.WhenAll(observers).WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
        session.Status.State.ShouldBe(RunLifecycleState.Completed);
    }

    [Fact]
    public async Task APauseRightAfterTheStart_IsNotLost()
    {
        for (var repetition = 0; repetition < 100; repetition++)
        {
            using var requested = new ManualResetEventSlim();
            var algorithm = new SteppingAlgorithm(
                int.MaxValue, BeforeState: () => requested.Wait(TestContext.Current.CancellationToken));
            var session = CreateSession(algorithm);
            session.Start();
            session.RequestPause();
            requested.Set();

            (await session.WaitForPauseAsync()).ShouldBe(new RunStatus(RunLifecycleState.Paused));
            Step(session.Run.LastState).ShouldBe(1);
        }
    }

    [Fact]
    public async Task CancelingAtAnyMoment_EndsTheRunAndDisposesItsIteratorOnce()
    {
        for (var repetition = 0; repetition < 300; repetition++)
        {
            var begun = 0;
            var disposals = 0;
            var session = CreateSession(new SteppingAlgorithm(
                1 + (repetition % 40),
                BeforeState: () => Volatile.Write(ref begun, 1),
                AfterEnd: () => Interlocked.Increment(ref disposals)));

            await Task.WhenAll(
                Task.Run(session.Start),
                Task.Run(session.RequestPause),
                Task.Run(session.Start),
                Task.Run(() =>
                {
                    Thread.SpinWait(repetition * 20);
                    return session.Cancel();
                }));

            var status = await session.WaitForEndAsync();
            status.State.ShouldBeOneOf(RunLifecycleState.Completed, RunLifecycleState.Canceled);
            status.PauseRequested.ShouldBeFalse();
            session.Run.LifecycleState.ShouldBe(status.State);
            if (begun > 0)
                disposals.ShouldBe(1);
        }
    }

    // A token linked to the one of the session cancels the run only once the callbacks execute. The run must rest until then.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancelingARunThatRests_ComputesNothingMore(bool paused)
    {
        for (var repetition = 0; repetition < 100; repetition++)
        {
            var iterations = 0;
            var disposals = 0;
            CancellationTokenSource? linked = null;
            var algorithm = new SteppingAlgorithm(
                int.MaxValue,
                BeforeState: () => Interlocked.Increment(ref iterations),
                AfterEnd: () => Interlocked.Increment(ref disposals));
            var session = RunSession.Create(token =>
            {
                linked = CancellationTokenSource.CreateLinkedTokenSource(token);
                return CreateRun(algorithm, linked.Token);
            });
            using var disposal = linked;
            if (paused)
            {
                session.Start();
                session.RequestPause();
                await session.WaitForPauseAsync();
            }

            var iterationsBefore = iterations;

            // From a thread of the pool, so that the execution can start before the callbacks do.
            await Task.Run(() =>
            {
                session.Cancel();
                Thread.SpinWait(2_000);
            }, TestContext.Current.CancellationToken);

            (await session.WaitForEndAsync()).State.ShouldBe(RunLifecycleState.Canceled);
            session.Run.LifecycleState.ShouldBe(RunLifecycleState.Canceled);
            iterations.ShouldBe(iterationsBefore);
            disposals.ShouldBe(paused ? 1 : 0);
        }
    }

    // Every record notes the status at the moment it is written, and every observer copies the results as soon as it sees the
    // end. Both must agree with what is there much later.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnceTheStatusShowsTheEnd_NothingIsRecordedAnyMore(bool cancelWithinAnEvaluation)
    {
        var compareLater = new List<Action>();
        for (var repetition = 0; repetition < 30; repetition++)
        {
            var evaluations = 0;
            var lateRecords = new ConcurrentQueue<string>();
            RunSession? observed = null;
            var problem = new FuncProblem<RealVector, BoundedRealVectorSearchSpace>(candidate =>
            {
                if (cancelWithinAnEvaluation && Interlocked.Increment(ref evaluations) == 40 + repetition)
                    observed!.Cancel();
                // The other evaluations of the batch take longer than the one that cancels.
                Thread.SpinWait(200);
                return candidate[0];
            }, new BoundedRealVectorSearchSpace(2, -5.0, 5.0), SingleObjective.Minimize)
            {
                MaxDegreeOfParallelism = 4
            };
            var algorithm = new GeneticAlgorithm<RealVector>
            {
                Creator = new UniformDistributedCreator(),
                Crossover = new SinglePointCrossover(),
                Mutator = new GaussianMutator(positions: 0.5, mutationStrength: 0.2),
                PopulationSize = 8,
                MaximumGenerations = null
            };
            var calls = algorithm.Calls.Trace(call => Note(call.Event));
            var batches = algorithm.Evaluator.Invocations.Trace(evaluation => Note(evaluation.Candidates.Count));
            var session = RunSession.Create(token =>
                algorithm.CreateRun(problem, RandomNumberGenerator.Create(42), [calls, batches], cancellationToken: token));
            observed = session;
            (int, int, object?) ReadResults()
            {
                return (session.Run.Result(calls).Snapshot().Count, session.Run.Result(batches).Snapshot().Count, session.Run.LastState);
            }
            var observers = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
            {
                await session.Follow(TestContext.Current.CancellationToken).LastAsync(TestContext.Current.CancellationToken);
                return ReadResults();
            })).ToList();

            session.Start();
            if (!cancelWithinAnEvaluation)
            {
                await session.WaitUntilAsync(_ => session.Run.LastState is not null);
                Thread.SpinWait(repetition * 500);
                session.Cancel();
            }

            var atTheEnd = await Task.WhenAll(observers).WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
            session.Status.State.ShouldBe(RunLifecycleState.Canceled);
            compareLater.Add(() =>
            {
                lateRecords.ShouldBeEmpty();
                var final = ReadResults();
                atTheEnd.ShouldAllBe(results => Equals(results, final));
                session.Run.Result(calls).Snapshot().Count.ShouldBe(2);
            });

            T Note<T>(T value)
            {
                if (observed!.Status.HasEnded)
                    lateRecords.Enqueue($"{value}");
                return value;
            }
        }

        await Task.Delay(50, TestContext.Current.CancellationToken);
        compareLater.ForEach(static compare => compare());
    }
}
