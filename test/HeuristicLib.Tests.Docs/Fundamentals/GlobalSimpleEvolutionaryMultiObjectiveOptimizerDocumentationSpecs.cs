#region g-semo-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.BoolVectors;
using HEAL.HeuristicLib.Evolutionary;
#endregion g-semo-imports

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public class GlobalSimpleEvolutionaryMultiObjectiveOptimizerDocumentationSpecs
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
        var algorithm = new NSGA2<BoolVector>
        {
            PopulationSize = 1,
            Creator = new RandomBoolVectorCreator(),
            Selector = new RandomSelector<BoolVector>(),
            Crossover = SelectFirstParentCrossover<BoolVector>.Instance,
            Mutator = new BitFlipMutator(),
            MutationRate = 1,
            Replacer = new NondominatedReplacer<BoolVector>(),
            MaximumGenerations = 10_000
        };

        var state = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);

        foreach (var member in state.Population.EvaluatedCandidates.OrderBy(member => member.ObjectiveVector[0]))
            Console.WriteLine($"{member.ObjectiveVector[0],2} leading ones, {member.ObjectiveVector[1],2} trailing zeros");
        #endregion g-semo-run

        // The page states that the front has eleven members, one for every number of leading ones.
        state.Population.EvaluatedCandidates.Select(member => (member.ObjectiveVector[0], member.ObjectiveVector[1])).Order()
            .ShouldBe(Enumerable.Range(0, 11).Select(ones => ((double)ones, 10.0 - ones)));
    }
}
