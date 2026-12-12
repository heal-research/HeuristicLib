using HEAL.HeuristicLib.Encodings.IntegerVectors;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Problems.MetaOptimization;
using HEAL.HeuristicLib.Problems.TestFunctions;
using IntegerUniformMutator = HEAL.HeuristicLib.Encodings.IntegerVectors.UniformMutator;
using UniformDistributedCreator = HEAL.HeuristicLib.Encodings.RealVectors.UniformDistributedCreator;

namespace HEAL.HeuristicLib.Tests.Scenarios.Problems.MetaOptimization;

public class MetaOptimizationTests
{
    [Fact]
    public void TestGAwithMutators()
    {
        //setup
        var problem = new TestFunctionProblem(new AckleyFunction(20));
        var ga = GeneticAlgorithm.Create(
          new UniformDistributedCreator(),
          new SimulatedBinaryCrossover(),
          new GaussianMutator(0.5, 0.5),
          selector: TournamentSelector.For(problem, tournamentSize: 2),
          evaluator: new ProblemEvaluator<RealVector>(),
          populationSize: 100,
          mutationRate: 0.25);

        //build meta problem (test some mutators and tournament sizes)
        var tunable = ga.AsTunable()
            .VaryBy("Mutator", ParameterRange.OneOf<IOperator<Mutation, RealVector>>(
                new GaussianMutator(0.5, 0.5),
                new GaussianMutator(0.5, 1),
                new PolynomialMutator(),
                new PolynomialMutator { Positions = 1 }))
            .VaryBy("Selector.TournamentSize", ParameterRange.Between(2, 8))
            .VaryBy("MutationRate", ParameterRange.Between(0.0, 1.0));
        var metaProblem = tunable.AsProblem(problem.Objective, (algorithm, random, ct) =>
        {
            // The generation limit depends on the population size, so the score sets it instead of a varied parameter.
            var limited = algorithm with { MaximumGenerations = 1000 / algorithm.PopulationSize };
            return limited.RunToCompletion(problem, random, cancellationToken: ct).Population.EvaluatedCandidates
                .MinBy(candidate => candidate.ObjectiveVector, problem.Objective.GetRequiredTotalOrder())!
                .ObjectiveVector;
        });
        var metaSpace = metaProblem.SearchSpace;

        //build meta alg
        var hc = HillClimber.Create(
          creator: metaSpace.CombineCreators(
            new UniformDistributedCreator(),
            new Encodings.IntegerVectors.UniformDistributedCreator()), //operator name clash ...
          mutator: metaSpace.CombineMutators(
            new PolynomialMutator(),
            new IntegerUniformMutator()),
          batchSize: 4);
        hc = hc with
        {
            Evaluator = hc.Evaluator
                .AsRepeated(11, ObjectiveVectorAggregation.Median)
                .Cached()
        };

        //run meta alg
        var finalState = hc
            .TerminatedAfterIterations(5)
            .RunToCompletion(metaProblem, RandomNumberGenerator.Create(42), cancellationToken: TestContext.Current.CancellationToken);

        metaProblem.SearchSpace.Contains(finalState.EvaluatedCandidate.Candidate).ShouldBeTrue();
        finalState.EvaluatedCandidate.ObjectiveVector.Count.ShouldBe(1);
        double.IsFinite(finalState.EvaluatedCandidate.ObjectiveVector[0]).ShouldBeTrue();
    }
}
