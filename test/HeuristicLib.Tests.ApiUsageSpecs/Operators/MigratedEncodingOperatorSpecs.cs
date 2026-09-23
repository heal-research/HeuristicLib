using HEAL.HeuristicLib.Encodings.BoolVectors;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Operators;

public class MigratedEncodingOperatorSpecs
{
    [Fact]
    public void RealOperators_ComposeThroughTheResolutionScope()
    {
        var space = new BoundedRealVectorSearchSpace(3, -10, 10);
        var problem = FuncProblem.Create(
            evaluateFunc: (RealVector candidate) => candidate.Sum(value => value * value),
            encoding: space,
            objective: SingleObjective.Minimize);
        var resolver = ResolutionScope.Create().For<RealVector, BoundedRealVectorSearchSpace, IProblem<RealVector, BoundedRealVectorSearchSpace>>(problem);
        var crossover = resolver.Resolve(new LocalCrossover());
        var mutator = resolver.Resolve(new UniformOnePositionMutator());
        var random = RandomNumberGenerator.Create(42);

        var children = crossover.Cross([new Parents<RealVector>([-2, 4, 6], [3, 1, -5])], random);
        var offspring = mutator.Mutate(children, random);

        offspring.Count.ShouldBe(1);
        space.Contains(offspring[0]).ShouldBeTrue();
    }

    [Fact]
    public void EncodingOperators_CanBeUsedDirectly()
    {
        var random = RandomNumberGenerator.Create(42);
        var bits = new SinglePositionBitFlipMutator().MutateCandidate([false, false, false], random);
        var order = new InsertionMutator().MutateCandidate(Permutation.Range(5), random);
        var coordinates = new DiscreteCrossover().CrossParents(new Parents<RealVector>([0, 1], [2, 3]), random);

        bits.TrueCount().ShouldBe(1);
        order.Count.ShouldBe(5);
        coordinates.Count.ShouldBe(2);
    }
}
