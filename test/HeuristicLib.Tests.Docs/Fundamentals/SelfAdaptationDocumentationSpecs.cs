#region self-adaptation-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;
#endregion self-adaptation-imports

namespace HEAL.HeuristicLib.Tests.Docs.Fundamentals;

public class SelfAdaptationDocumentationSpecs
{
    [Fact]
    public async Task SelfAdaptationWorksInAnEvolutionStrategyAndInAGeneticAlgorithm()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region self-adaptation-problem
        double[] scales = [1, 10, 100, 1000];
        var problem = FuncProblem.Create(
            (RealVector point) => point.Select((value, i) => Math.Pow(scales[i] * (value - 1), 2)).Sum(),
            new BoundedRealVectorSearchSpace(length: 4, minimum: -5, maximum: 5),
            SingleObjective.Minimize);
        #endregion self-adaptation-problem

        #region self-adaptation-evolution-strategy
        var evolutionStrategy = EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0, maximumGenerations: 100);

        var state = await evolutionStrategy.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
        var best = state.Population.EvaluatedCandidates
            .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!;

        RealVector point = best.Candidate.ObjectParameters;
        RealVector evolvedStepSizes = best.Candidate.StrategyParameters;
        #endregion self-adaptation-evolution-strategy

        // The page states these results: every variable reaches its optimum at 1, with a step size of its own.
        best.ObjectiveVector[0].ShouldBeLessThan(1e-9);
        point.ShouldAllBe(value => Math.Abs(value - 1) < 1e-4);
        evolvedStepSizes.Count.ShouldBe(4);

        #region self-adaptation-genetic-algorithm
        var stepSizes = StepSizeSelfAdaptation.ForVectors();

        var geneticAlgorithm = GeneticAlgorithm.Create(
                creator: CompositeCreator.Create(
                    new UniformDistributedCreator().On(stepSizes.ObjectParameters),
                    new ConstantVectorCreator(1.0).On(stepSizes.StepSizes)),
                crossover: CompositeCrossover.Create(
                    new DiscreteCrossover().On(stepSizes.ObjectParameters),
                    new UniformArithmeticCrossover().On(stepSizes.StepSizes)),
                mutator: new LogNormalSelfAdaptiveMutator(),
                selector: new TournamentSelector<SelfAdaptiveCandidate<RealVector, RealVector>>(tournamentSize: 7),
                mutationRate: 1.0,
                maximumGenerations: 100)
            .Decoded(stepSizes);
        #endregion self-adaptation-genetic-algorithm

        var selfAdaptive = await BestOf(geneticAlgorithm);
        var weaklySelected = await BestOf(geneticAlgorithm with
        {
            Algorithm = ((GeneticAlgorithm<SelfAdaptiveCandidate<RealVector, RealVector>>)geneticAlgorithm.Algorithm) with
            {
                Selector = new TournamentSelector<SelfAdaptiveCandidate<RealVector, RealVector>>(tournamentSize: 2)
            }
        });

        // The page states that strong selection solves the problem and that a tournament size of 2 does not.
        selfAdaptive.ShouldBeLessThan(1e-9);
        weaklySelected.ShouldBeGreaterThan(1);

        async Task<double> BestOf(IAlgorithm<RealVector, PopulationState<SelfAdaptiveCandidate<RealVector, RealVector>>> algorithm)
        {
            var result = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: cancellationToken);
            return result.Population.EvaluatedCandidates.Min(candidate => candidate.ObjectiveVector[0]);
        }
    }
}
