#region g-semo-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Evolutionary;
#endregion g-semo-imports

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public class GsemoDocumentationSpecs
{
    [Fact]
    public async Task TheArchiveCoversTheWholeFront()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region g-semo-problem
        var problem = FuncProblem.Create(
            (BoolVector bits) => new ObjectiveVector(
                bits.TakeWhile(bit => bit).Count(),
                bits.Reverse().TakeWhile(bit => !bit).Count()),
            new BoolVectorSearchSpace(Length: 10),
            MultiObjective.Maximize(2));
        #endregion g-semo-problem

        #region g-semo-run
        var algorithm = GSEMO.Create(new RandomBoolVectorCreator(), new BitFlipMutator(), maximumIterations: 10_000);

        var state = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);

        foreach (var member in state.Population.EvaluatedCandidates.OrderBy(member => member.ObjectiveVector[0]))
            Console.WriteLine($"{member.ObjectiveVector[0],2} leading ones, {member.ObjectiveVector[1],2} trailing zeros");
        #endregion g-semo-run

        // The page states that the front has eleven members, one for every number of leading ones.
        state.Population.EvaluatedCandidates.Select(member => (member.ObjectiveVector[0], member.ObjectiveVector[1])).Order()
            .ShouldBe(Enumerable.Range(0, 11).Select(ones => ((double)ones, 10.0 - ones)));

        #region g-semo-batch
        var batched = algorithm with { BatchSize = 10, MaximumIterations = 1_000 };
        #endregion g-semo-batch

        // The page states how many candidates this run evaluates.
        var evaluations = new Counter();
        var run = batched.CreateRun(
            problem, RandomNumberGenerator.Create(seed: 42), [batched.Evaluator.Invocations.CountingCandidates(evaluations)],
            cancellationToken: cancellationToken);
        await run.CompleteAsync();
        run.Result(evaluations).CurrentCount.ShouldBe(9_991);
    }
}
