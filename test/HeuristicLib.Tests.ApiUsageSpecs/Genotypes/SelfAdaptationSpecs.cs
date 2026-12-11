using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.Composite;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
using MixedCandidate = HEAL.HeuristicLib.Encodings.Composite.CompositeCandidate<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.RealVectors.RealVector>;
using MixedSpace = HEAL.HeuristicLib.Encodings.Composite.CompositeSearchSpace<HEAL.HeuristicLib.Encodings.Permutations.Permutation, HEAL.HeuristicLib.Encodings.Permutations.PermutationSearchSpace, HEAL.HeuristicLib.Encodings.RealVectors.RealVector, HEAL.HeuristicLib.Encodings.RealVectors.BoundedRealVectorSearchSpace>;

namespace HEAL.HeuristicLib.Tests.ApiUsageSpecs.Genotypes;

public sealed class SelfAdaptationSpecs
{
    // The self-adaptive evolution strategy as it is published is one call. Only the initial step size depends on the
    // problem; the results carry each candidate's evolved step sizes.
    [Fact]
    public void SelfAdaptiveEvolutionStrategy_IsOneCall()
    {
        var problem = new TestFunctionProblem(new SphereFunction(5));
        var algorithm = EvolutionStrategy.SelfAdaptive(initialStepSize: 1.0, maximumGenerations: 150);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(11), cancellationToken: TestContext.Current.CancellationToken);

        var best = Best(state.Population, problem.Objective);
        best.ObjectiveVector[0].ShouldBeLessThan(1e-4);
        best.Candidate.StrategyParameters.ShouldAllBe(stepSize => stepSize < 0.1);
    }

    // Self-adaptive step sizes belong to the searched representation: an unchanged evolution strategy searches object
    // parameters with step sizes, decoded to the object parameters for an ordinary real-vector problem. Each part is
    // created and recombined by operators of its own space, and the results carry the evolved step sizes.
    [Fact]
    public void SelfAdaptiveEvolutionStrategy_EvolvesStepSizesThatTheProblemNeverSees()
    {
        var problem = new TestFunctionProblem(new SphereFunction(5));
        var stepSizes = StepSizeSelfAdaptation.ForVectors();

        var algorithm = EvolutionStrategy.Create(
                creator: CompositeCreator.Create(
                    new UniformDistributedCreator().On(stepSizes.ObjectParameters),
                    new ConstantVectorCreator(1.0).On(stepSizes.StepSizes)),
                mutator: new LogNormalSelfAdaptiveMutator(),
                crossover: CompositeCrossover.Create(
                    new SinglePointCrossover().On(stepSizes.ObjectParameters),
                    new UniformArithmeticCrossover().On(stepSizes.StepSizes)),
                populationSize: 10,
                numberOfChildren: 40,
                maximumGenerations: 150)
            .Decoded(stepSizes);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(11), cancellationToken: TestContext.Current.CancellationToken);

        var best = Best(state.Population, problem.Objective);
        best.ObjectiveVector[0].ShouldBeLessThan(1e-4);
        best.Candidate.StrategyParameters.ShouldAllBe(stepSize => stepSize < 0.1);
    }

    // Whether every position has its own step size is part of the configuration, not of each candidate.
    [Fact]
    public void SelfAdaptiveEvolutionStrategy_CanShareOneStepSizeAcrossAllPositions()
    {
        var problem = new TestFunctionProblem(new SphereFunction(5));
        var stepSize = StepSizeSelfAdaptation.ForVectors(stepSizePerPosition: false);

        var algorithm = EvolutionStrategy.Create(
                creator: CompositeCreator.Create(
                    new UniformDistributedCreator().On(stepSize.ObjectParameters),
                    new ConstantVectorCreator(1.0).On(stepSize.StepSizes)),
                mutator: new LogNormalSelfAdaptiveMutator(),
                populationSize: 10,
                numberOfChildren: 40,
                maximumGenerations: 150)
            .Decoded(stepSize);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(11), cancellationToken: TestContext.Current.CancellationToken);

        var best = Best(state.Population, problem.Objective);
        best.ObjectiveVector[0].ShouldBeLessThan(1e-4);
        best.Candidate.StrategyParameters.ShouldHaveSingleItem();
    }

    // The problem never sees the step sizes, yet validation checks their operators: it checks the wrapped algorithm against
    // the self-adaptive search space the decoder derives. Step sizes are positive, so creating them as zero is reported.
    [Fact]
    public void Validation_ChecksStepSizeOperatorsAgainstTheDerivedStrategySpace()
    {
        var problem = new TestFunctionProblem(new SphereFunction(5));
        var stepSizes = StepSizeSelfAdaptation.ForVectors();

        var algorithm = EvolutionStrategy.Create(
                creator: CompositeCreator.Create(
                    new UniformDistributedCreator().On(stepSizes.ObjectParameters),
                    new ConstantVectorCreator(0.0).On(stepSizes.StepSizes)),
                mutator: new LogNormalSelfAdaptiveMutator(),
                populationSize: 10,
                numberOfChildren: 40,
                maximumGenerations: 150)
            .Decoded(stepSizes);

        var diagnostic = algorithm.Validate(problem).Diagnostics.ShouldHaveSingleItem();

        diagnostic.Path.ShouldBe("Algorithm.Creator.Slots[1].Operator");
        diagnostic.Message.ShouldContain($"{nameof(ConstantVectorCreator)} does not ensure Bounds([1E-12]");
    }

    // Step sizes for the real-valued component of a mixed problem, with no candidate, search space or component types
    // of the user's own. The real-vector self-adaptive mutator works on the adapted component with its step sizes, and
    // the permutation keeps its own operators. Neither slot holds a component the search space lists: the one spans the
    // step sizes and a part of the object parameters, the other is the rest of them. So the composite keeps the others.
    [Fact]
    public void SelfAdaptationOfOneComponent_ReusesTheRealVectorOperators()
    {
        var problem = new MixedProblem(length: 6, dimensions: 4);
        var stepSizes = StepSizeSelfAdaptation.For(MixedSpace.Part2);

        var algorithm = EvolutionStrategy.Create(
                creator: CompositeCreator.Create(
                    problem.SearchSpace.CombineCreators(new RandomPermutationCreator(), new UniformDistributedCreator()).On(stepSizes.ObjectParameters),
                    new ConstantVectorCreator(1.0).On(stepSizes.StepSizes)),
                mutator: CompositeMutator.Create(
                    new SwapMutator().AppliedAtRate(0.5).On(stepSizes.ObjectParameters.Then(MixedSpace.Part1)),
                    new LogNormalSelfAdaptiveMutator().On(stepSizes.Adapted)).KeepOthers(),
                crossover: CompositeCrossover.Create(
                    problem.SearchSpace.CombineCrossovers(new OrderCrossover(), new SinglePointCrossover()).On(stepSizes.ObjectParameters),
                    new UniformArithmeticCrossover().On(stepSizes.StepSizes)),
                populationSize: 10,
                numberOfChildren: 40,
                maximumGenerations: 150)
            .Decoded(stepSizes);

        var state = algorithm.RunToCompletion(problem, RandomNumberGenerator.Create(11), cancellationToken: TestContext.Current.CancellationToken);

        var best = Best(state.Population, problem.Objective);
        best.Candidate.StrategyParameters.ShouldAllBe(stepSize => stepSize < 0.5);
        state.Population.Candidates.ShouldAllBe(candidate => stepSizes.SearchSpace(problem.SearchSpace).Contains(candidate));
    }

    private static EvaluatedCandidate<TCandidate> Best<TCandidate>(Population<TCandidate> population, ObjectiveDirections objective)
    {
        return population.EvaluatedCandidates.MinBy(candidate => candidate.ObjectiveVector, objective.GetRequiredTotalOrder())!;
    }

    // Displacement of a permutation from the identity plus the sphere function of a real vector, both minimized.
    private sealed class MixedProblem(int length, int dimensions)
        : Problem<MixedProblem, MixedCandidate, MixedSpace>(SingleObjective.Minimize, new MixedSpace(new PermutationSearchSpace(length), new BoundedRealVectorSearchSpace(dimensions, -5, 5)))
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<MixedCandidate> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return [.. candidates.Select(candidate => new ObjectiveVector(Cost(candidate)))];
        }

        private static double Cost(MixedCandidate candidate)
        {
            var (order, point) = candidate;
            return order.Select((element, position) => Math.Abs(element - position)).Sum() + point.Sum(x => x * x);
        }
    }
}
