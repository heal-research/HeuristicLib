#region agnostic-wrapper-imports
using HEAL.HeuristicLib;
using HEAL.HeuristicLib.Evolutionary;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.RealVectors;
#endregion agnostic-wrapper-imports

namespace HEAL.HeuristicLib.Tests.Docs.Extending;

#region agnostic-wrapper-type
public interface IHasKnownOptimum
{
    double Optimum { get; }
}

internal sealed record OptimumGapEvaluator<TCandidate> : WrappingOperator<Evaluation, TCandidate>
{
    public OptimumGapEvaluator(IOperator<Evaluation, TCandidate> childEvaluator)
        : base(childEvaluator)
    {
    }

    public override bool Supports(ExecutionSignature execution)
    {
        return base.Supports(execution)
        && execution.Problem.IsAssignableTo(typeof(IHasKnownOptimum));
    }

    protected override void Validate(ValidationContext context)
    {
        base.Validate(context);
        // The known optimum is one number.
        context.RequireSingleObjective();
    }

    protected override IExecutor CreateExecutor<TSearchSpace, TProblem, TSearchState>(
        ResolutionScope<TCandidate, TSearchSpace, TProblem, TSearchState> scope)
    {
        // Supports has already accepted the run's problem, so it has a known optimum.
        if (scope.Problem is not IHasKnownOptimum problem)
            throw ExecutionSignature.Mismatch(this,
                ExecutionSignature.Describe(typeof(ISearchSpace<TCandidate>), typeof(IHasKnownOptimum)),
                ExecutionSignature.Describe(typeof(TSearchSpace), typeof(TProblem), typeof(TSearchState)));

        return new Executor(scope.Resolve(ChildOperator), problem);
    }

    private sealed class Executor(IEvaluationExecutor<TCandidate> child, IHasKnownOptimum problem)
        : EvaluationExecutor<TCandidate>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(
            IReadOnlyList<TCandidate> candidates,
            IRandomNumberGenerator random)
        {
            return SubtractOptimum(child.Evaluate(candidates, random));
        }

        // The child scores from its own quality of the current solution, so the optimum is added back first.
        public override IReadOnlyList<ObjectiveVector>? TryScore(
            Neighbors<TCandidate> neighbors,
            ObjectiveVector quality,
            IRandomNumberGenerator random)
        {
            var scores = child.TryScore(neighbors, quality[0] + problem.Optimum, random);
            return scores is null ? null : SubtractOptimum(scores);
        }

        public override IReadOnlyList<ObjectiveVector> EvaluateWithinLimit(
            IReadOnlyList<TCandidate> candidates,
            IRandomNumberGenerator random)
        {
            return SubtractOptimum(child.EvaluateWithinLimit(candidates, random));
        }

        private ObjectiveVector[] SubtractOptimum(IReadOnlyList<ObjectiveVector> objectives)
        {
            return [.. objectives.Select(objective => new ObjectiveVector(objective[0] - problem.Optimum))];
        }
    }
}
#endregion agnostic-wrapper-type

#region agnostic-wrapper-problem
public sealed class ShiftedSphereProblem()
    : Problem<ShiftedSphereProblem, RealVector, BoundedRealVectorSearchSpace>(
        SingleObjective.Minimize, new BoundedRealVectorSearchSpace(1, -10.0, 10.0)),
    IHasKnownOptimum
{
    public double Optimum => 1.0;

    public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
    {
        return [.. candidates.Select(candidate => new ObjectiveVector((candidate[0] * candidate[0]) + Optimum))];
    }
}
#endregion agnostic-wrapper-problem

public sealed class TwoObjectiveShiftedProblem()
    : Problem<TwoObjectiveShiftedProblem, RealVector, BoundedRealVectorSearchSpace>(
        MultiObjective.Minimize(2), new BoundedRealVectorSearchSpace(1, -10.0, 10.0)),
    IHasKnownOptimum
{
    public double Optimum => 1.0;

    public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random, CancellationToken cancellationToken = default) =>
        [.. candidates.Select(candidate => new ObjectiveVector((candidate[0] * candidate[0]) + Optimum, candidate[0]))];
}

public sealed class AgnosticWrapperDocumentationSpecs
{
    [Fact]
    public async Task TheWrapperReadsTheInterfaceOfTheRunsProblem()
    {
        var cancellationToken = TestContext.Current.CancellationToken;

        #region agnostic-wrapper-run
        var problem = new ShiftedSphereProblem();
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            Creator = new UniformDistributedCreator(),
            Crossover = SelectFirstParentCrossover<RealVector>.Instance,
            Mutator = new NoChangeMutator<RealVector>(),
            Evaluator = new OptimumGapEvaluator<RealVector>(new ProblemEvaluator<RealVector>()),
            PopulationSize = 4,
            MaximumGenerations = 2
        };

        var finalState = await algorithm.RunToCompletionAsync(problem, RandomNumberGenerator.Create(seed: 42),
            cancellationToken: cancellationToken);
        #endregion agnostic-wrapper-run

        finalState.Population.EvaluatedCandidates.ShouldNotBeEmpty();
        foreach (var evaluated in finalState.Population.EvaluatedCandidates)
            evaluated.ObjectiveVector[0].ShouldBe(evaluated.Candidate[0] * evaluated.Candidate[0], 1e-9);
    }

    [Fact]
    public void ARunTypedByTheProblemInterfaceHidesTheCapability()
    {
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            Creator = new UniformDistributedCreator(),
            Crossover = SelectFirstParentCrossover<RealVector>.Instance,
            Mutator = new NoChangeMutator<RealVector>(),
            Evaluator = new OptimumGapEvaluator<RealVector>(new ProblemEvaluator<RealVector>())
        };
        IProblem<RealVector, BoundedRealVectorSearchSpace> viaInterface = new ShiftedSphereProblem();

        Should.Throw<InvalidOperationException>(() => algorithm.CreateRun(viaInterface, RandomNumberGenerator.Create(seed: 42)));
    }

    [Fact]
    public void ARunWhoseProblemLacksTheInterfaceIsNotSupported()
    {
        var wrapper = new OptimumGapEvaluator<RealVector>(new ProblemEvaluator<RealVector>());
        var withOptimum = ExecutionSignature.For<BoundedRealVectorSearchSpace, ShiftedSphereProblem, PopulationState<RealVector>>();
        var withoutOptimum = ExecutionSignature.For<
            BoundedRealVectorSearchSpace,
            FuncProblem<RealVector, BoundedRealVectorSearchSpace>,
            PopulationState<RealVector>>();

        wrapper.Supports(withOptimum).ShouldBeTrue();
        wrapper.Supports(withoutOptimum).ShouldBeFalse();
    }

    [Fact]
    public void AProblemWithSeveralObjectivesIsRejectedBeforeTheRunStarts()
    {
        var algorithm = new GeneticAlgorithm<RealVector>
        {
            Creator = new UniformDistributedCreator(),
            Crossover = SelectFirstParentCrossover<RealVector>.Instance,
            Mutator = new NoChangeMutator<RealVector>(),
            Evaluator = new OptimumGapEvaluator<RealVector>(new ProblemEvaluator<RealVector>()),
            PopulationSize = 4,
            MaximumGenerations = 2
        };
        var problem = new TwoObjectiveShiftedProblem();

        // The problem implements the interface, so its type is accepted; the objective count is a value.
        var exception = Should.Throw<InvalidOperationException>(() => algorithm.CreateRun(problem, RandomNumberGenerator.Create(seed: 42)));

        exception.Message.ShouldContain("single-objective");
    }
}
