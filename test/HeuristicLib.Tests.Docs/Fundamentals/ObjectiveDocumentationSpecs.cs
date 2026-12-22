using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public sealed class ObjectiveDocumentationSpecs
{
    [Fact]
    public async Task TheTotalOrderPicksTheBestCandidateInEitherDirection()
    {
        foreach (var objective in new[] { SingleObjective.Minimize, SingleObjective.Maximize })
        {
            var problem = FuncProblem.Create(
                (RealVector candidate) => candidate.Sum(), new BoundedRealVectorSearchSpace(length: 2, minimum: 0, maximum: 1), objective);
            var state = await GeneticAlgorithm
                .Create(new UniformDistributedCreator(), new UniformArithmeticCrossover(), new UniformMutator(), populationSize: 10, maximumGenerations: 2)
                .RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 1), cancellationToken: TestContext.Current.CancellationToken);

            #region best-candidate
            var best = state.Population.EvaluatedCandidates
                .MinBy(
                    candidate => candidate.ObjectiveVector,
                    problem.Objective.GetRequiredTotalOrder())!;
            #endregion best-candidate

            var values = state.Population.EvaluatedCandidates.Select(candidate => candidate.ObjectiveVector[0]).ToArray();
            best.ObjectiveVector[0].ShouldBe(objective == SingleObjective.Minimize ? values.Min() : values.Max());
        }
    }
}
