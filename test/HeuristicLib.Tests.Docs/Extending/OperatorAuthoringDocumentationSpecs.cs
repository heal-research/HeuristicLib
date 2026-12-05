#region adjacent-swap-imports
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Random;
#endregion adjacent-swap-imports
using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;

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

#region forwarding-evaluator
public sealed partial record ForwardingEvaluator(IOperator<Evaluation, RealVector> Inner)
    : Evaluator<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
{
    protected override IEvaluationExecutor<RealVector> CreateExecutor<TSearchState>(
        ResolutionScope<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, TSearchState> scope)
    {
        var inner = scope.Resolve(Inner);
        return new Executor(inner);
    }

    private sealed class Executor(IEvaluationExecutor<RealVector> inner)
        : EvaluationExecutor<RealVector>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(
            IReadOnlyList<RealVector> candidates,
            IRandomNumberGenerator random)
        {
            return inner.Evaluate(candidates, random);
        }
    }
}
#endregion forwarding-evaluator

#region forwarding-evaluator-parameters
public sealed partial record ForwardingEvaluator
{
    public static Parameter<ForwardingEvaluator, IOperator<Evaluation, RealVector>> InnerParameter { get; } =
        new(nameof(Inner), static evaluator => evaluator.Inner, static (evaluator, value) => evaluator with { Inner = value });

    public static IReadOnlyList<IParameter> Parameters { get; } = [InnerParameter];

    public override IReadOnlyList<IParameter> GetParameters()
    {
        return [.. base.GetParameters(), .. Parameters];
    }
}
#endregion forwarding-evaluator-parameters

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
            .RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42), ct: TestContext.Current.CancellationToken);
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

    [Fact]
    public async Task TheForwardingEvaluatorReturnsWhatItsChildReturns()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover(),
            new GaussianMutator(positions: 0.5, mutationStrength: 0.1),
            evaluator: new ForwardingEvaluator(new FirstValueEvaluator()),
            populationSize: 6,
            maximumGenerations: 3);

        var finalState = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 42), ct: TestContext.Current.CancellationToken);

        var evaluatedCandidates = finalState.Population.EvaluatedCandidates;
        evaluatedCandidates.Select(evaluated => evaluated.ObjectiveVector[0])
            .ShouldBe(evaluatedCandidates.Select(evaluated => evaluated.Candidate[0]));
    }

    #region first-value-evaluator
    private sealed record FirstValueEvaluator
        : StatelessEvaluator<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(
            IReadOnlyList<RealVector> candidates,
            IRandomNumberGenerator random,
            BoundedRealVectorSearchSpace searchSpace,
            TestFunctionProblem problem)
        {
            return candidates.Select(candidate => new ObjectiveVector(candidate[0])).ToArray();
        }
    }
    #endregion first-value-evaluator
}
