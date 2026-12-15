#region adjacent-swap-imports
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;
#endregion adjacent-swap-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;

namespace HEAL.HeuristicLib.Tests.Docs.Extending;

#region adjacent-swap-mutator
public sealed record AdjacentSwapMutator : SingleCandidateMutator<Permutation>
{
    public override Permutation MutateCandidate(
        Permutation parent,
        IRandomNumberGenerator random)
    {
        if (parent.Count < 2)
        {
            return parent;
        }

        var index = random.NextInt(parent.Count - 1);
        return parent.Swap(index, index + 1);
    }
}
#endregion adjacent-swap-mutator

public sealed class OperatorAuthoringDocumentationSpecs
{
    [Fact]
    public async Task TheAdjacentSwapMutatorFillsAMutatorSlot()
    {
        var problem = FuncProblem.Create(
            (Permutation tour) => tour.Select((city, position) => Math.Abs(city - position)).Sum(),
            new PermutationSearchSpace(6),
            SingleObjective.Minimize);

        #region adjacent-swap-usage
        var algorithm = GeneticAlgorithm.For(problem) with
        {
            Mutator = new AdjacentSwapMutator(),
            MutationRate = 0.1
        };
        #endregion adjacent-swap-usage

        var finalState = await (algorithm with { PopulationSize = 10, MaximumGenerations = 5 })
            .RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: TestContext.Current.CancellationToken);
        finalState.Population.EvaluatedCandidates
            .ShouldAllBe(evaluated => evaluated.Candidate.Order().SequenceEqual(Enumerable.Range(0, 6)));
    }

    [Fact]
    public void TheAdjacentSwapMutatorSwapsNeighbors()
    {
        var parent = new Permutation(0, 1, 2, 3, 4);

        var child = new AdjacentSwapMutator().MutateCandidate(parent, RandomNumberGenerator.Create(seed: 7));

        var changed = Enumerable.Range(0, parent.Count).Where(position => child[position] != parent[position]).ToArray();
        changed.Length.ShouldBe(2);
        (changed[1] - changed[0]).ShouldBe(1);
    }
}
