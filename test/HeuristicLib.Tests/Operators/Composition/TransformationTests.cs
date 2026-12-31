using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.RealVectors;
using static HEAL.HeuristicLib.Tests.Operators.Composition.CompositionFixture;

namespace HEAL.HeuristicLib.Tests.Operators.Composition;

public sealed class TransformationTests
{
    [Fact]
    public void TransformWith_ChoosesTheTypeByItsArgument()
    {
        MutatedOperator<Creation, RealVector> mutatedCreator = new Constant(1).TransformWith(new Add(1));
        RefinedOperator<Creation, RealVector> refinedCreator = new Constant(1).TransformWith(new Halve());
        MutatedOperator<Crossover, RealVector> mutatedCrossover = new Digits().TransformWith(new Add(1));
        RefinedOperator<Crossover, RealVector> refinedCrossover = new Digits().TransformWith(new Halve());
        RefinedOperator<Mutation, RealVector> refinedMutator = new Add(1).TransformWith(new Halve());
        MutatedOperator<Mutation, RealVector> mutatedMutator = new Add(1).TransformWith(new Add(2));
        MutatedOperator<Refinement, RealVector> mutatedRefiner = new Halve().TransformWith(new Add(1));
        RefinedOperator<Refinement, RealVector> refinedRefiner = new Halve().TransformWith(new Halve());
        var parents = Vectors(1, 2).ToParentPairs();

        Scope().Resolve(mutatedCreator).Create(2, Rng()).Numbers().ShouldBe([2, 2]);
        Scope().Resolve(refinedCreator).Create(2, Rng()).Numbers().ShouldBe([0.5, 0.5]);
        Scope().Resolve(mutatedCrossover).Cross(parents, Rng()).Numbers().ShouldBe([13]);
        Scope().Resolve(refinedCrossover).Cross(parents, Rng()).Numbers().ShouldBe([6]);
        Mutate(refinedMutator, 1, 2).ShouldBe([1, 1.5]);
        Mutate(mutatedMutator, 1, 2).ShouldBe([4, 5]);
        Refine(mutatedRefiner, 2, 4).ShouldBe([2, 3]);
        Refine(refinedRefiner, 2, 4).ShouldBe([0.5, 1]);
    }

    [Fact]
    public void TheRefiner_IsOneStepBelowTheCrossover()
    {
        var algorithm = GeneticAlgorithm.Create(new Uniform(), new Digits().TransformWith(new Halve().AsIterated(2)), new Noise());

        var changed = algorithm.WithParameterValue("Crossover.Refiner.Iterations", 5);

        ((RefinedOperator<Crossover, RealVector>)changed.Crossover).Refiner.ShouldBe(new Halve().AsIterated(5));
    }

    [Fact]
    public void ARepairAfterMutation_ReachesOnlyMutatedCandidatesInAGeneticAlgorithm()
    {
        // With a rate of 0, neither the mutation nor its repair runs. A refiner slot would refine everything.
        var algorithm = GeneticAlgorithm.Create(new Constant(4), new RandomParent(), new Add(1).TransformWith(new Halve()), populationSize: 4, maximumGenerations: 3, mutationRate: 0);

        algorithm.CreateRun(Problem, Rng(), cancellationToken: TestContext.Current.CancellationToken).Complete().Population.Candidates.Numbers().Distinct().ShouldBe([4]);
    }
}
