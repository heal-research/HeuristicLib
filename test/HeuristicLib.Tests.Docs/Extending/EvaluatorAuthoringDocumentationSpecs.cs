#region evaluator-authoring-imports
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;
#endregion evaluator-authoring-imports
using HEAL.HeuristicLib.Algorithms;

namespace HEAL.HeuristicLib.Tests.Docs.Extending;

#region clamping-evaluator
public sealed record ClampingEvaluator
    : StatelessEvaluator<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
{
    public override IReadOnlyList<ObjectiveVector> Evaluate(
        IReadOnlyList<RealVector> candidates,
        IRandomNumberGenerator random,
        BoundedRealVectorSearchSpace searchSpace,
        TestFunctionProblem problem)
    {
        var clamped = candidates
            .Select(candidate => candidate.Clamp(searchSpace.Minimum, searchSpace.Maximum))
            .ToArray();
        return problem.Evaluate(clamped, random);
    }
}
#endregion clamping-evaluator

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

public sealed class EvaluatorAuthoringDocumentationSpecs
{
    [Fact]
    public void TheClampingEvaluatorEvaluatesTheNearestCandidateInBounds()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var searchSpace = problem.SearchSpace;
        var maximum = searchSpace.Maximum[0];
        var minimum = searchSpace.Minimum[0];
        var outside = new RealVector(maximum + 3.0, minimum - 3.0);
        var corner = new RealVector(maximum, minimum);

        var objectives = new ClampingEvaluator().Evaluate([outside, corner], RandomNumberGenerator.Create(seed: 1), searchSpace, problem);

        objectives[0].ShouldBe(objectives[1]);
    }

    [Fact]
    public async Task TheForwardingEvaluatorReturnsWhatItsChildReturns()
    {
        var problem = new TestFunctionProblem(new SphereFunction(dimension: 2));
        var algorithm = GeneticAlgorithm.Create(
            new UniformDistributedCreator(),
            new UniformArithmeticCrossover(),
            new GaussianMutator(positions: 0.5, mutationStrength: 0.1),
            evaluator: new ForwardingEvaluator(new ClampingEvaluator()),
            populationSize: 6,
            maximumGenerations: 3);

        var finalState = await algorithm.RunToCompletionAsync(
            problem, RandomNumberGenerator.Create(seed: 42), cancellationToken: TestContext.Current.CancellationToken);

        var evaluatedCandidates = finalState.Population.EvaluatedCandidates;
        var clampingEvaluator = new ClampingEvaluator();
        var expected = clampingEvaluator.Evaluate(
            [.. evaluatedCandidates.Select(evaluated => evaluated.Candidate)],
            RandomNumberGenerator.Create(seed: 1),
            problem.SearchSpace,
            problem);
        evaluatedCandidates.Select(evaluated => evaluated.ObjectiveVector).ShouldBe(expected);
    }
}
