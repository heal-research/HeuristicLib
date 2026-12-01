using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Operators.Creators;
using HEAL.HeuristicLib.Operators.Evaluators;
using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Operators.Mutators;
using HEAL.HeuristicLib.Operators.Refiners;
using HEAL.HeuristicLib.Operators.Replacers;
using HEAL.HeuristicLib.Operators.Selectors;
using HEAL.HeuristicLib.Operators.Terminators;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.TestFunctions;

namespace HEAL.HeuristicLib.Tests.Operators;

/// <summary>
/// Every role's resolution check, over one bound operator per role.
/// </summary>
/// <remarks>
/// The nine roles share one migration shape, and each declares its own <c>TryResolve</c> next to itself. That the
/// shape is identical is what makes the roles interchangeable to reason about, so it is worth a test rather than an
/// assumption: an operator written for a search space and problem resolves over exactly those, is reported over
/// anything else, and never throws out of the check.
/// </remarks>
public class BoundRoleResolutionTests
{
    private static readonly TestFunctionProblem Problem = new(new SphereFunction(1));
    private static IProblem<RealVector, BoundedRealVectorSearchSpace> WiderProblem => Problem;

    public static TheoryData<string> Roles => new(BoundOperators.Keys);

    [Theory]
    [MemberData(nameof(Roles))]
    public void ABoundOperator_ResolvesOverItsOwnSearchSpaceAndProblem(string role)
    {
        var (succeeded, executor, reason) = TryResolve(role, Problem);

        succeeded.ShouldBeTrue();
        executor.ShouldNotBeNull();
        reason.ShouldBeNull();
    }

    [Theory]
    [MemberData(nameof(Roles))]
    public void ABoundOperator_IsReportedOverAWiderProblem(string role)
    {
        var (succeeded, executor, reason) = TryResolve(role, WiderProblem);

        succeeded.ShouldBeFalse();
        executor.ShouldBeNull();
        reason.ShouldNotBeNull();
        reason.ShouldContain(nameof(TestFunctionProblem));
    }

    /// <summary>
    /// The typed form is the same check with the binding named once, so it must agree with the untyped form.
    /// </summary>
    /// <remarks>
    /// All nine have one, including the two state-aware roles: their scope carries the search state as a fourth
    /// type argument and derives from the triple scope, so one object serves every role an algorithm resolves and
    /// no call site names anything.
    /// </remarks>
    [Theory]
    [MemberData(nameof(Roles))]
    public void TheTypedForm_AgreesWithTheUntypedForm(string role)
    {
        var throughUntyped = TryResolve(role, WiderProblem);
        var throughTyped = TryResolve(role, WiderProblem, viaTypedScope: true);

        throughTyped.Succeeded.ShouldBe(throughUntyped.Succeeded);
        throughTyped.Execution.ShouldBe(throughUntyped.Execution);
        throughTyped.Reason.ShouldBe(throughUntyped.Reason);

        var accepted = TryResolve(role, Problem, viaTypedScope: true);
        accepted.Succeeded.ShouldBeTrue();
        accepted.Execution.ShouldNotBeNull();
        accepted.Reason.ShouldBeNull();
    }

    private static (bool Succeeded, IExecutor? Execution, string? Reason) TryResolve<TProblem>(
        string role, TProblem problem, bool viaTypedScope = false)
        where TProblem : class, IProblem<RealVector, BoundedRealVectorSearchSpace>
    {
        var scope = ResolutionScope.Create();
        var typed = scope.For<RealVector, BoundedRealVectorSearchSpace, TProblem>(problem);
        var stateScope = scope.For<RealVector, BoundedRealVectorSearchSpace, TProblem, SingleSolutionState<RealVector>>(problem);

        switch (BoundOperators[role])
        {
            case IOperator<Creation, RealVector> creator:
                {
                    ICreationExecutor<RealVector>? executor;
                    var succeeded = viaTypedScope
                        ? typed.TryResolve(creator, out executor, out var reason)
                        : scope.TryResolve<RealVector, BoundedRealVectorSearchSpace, TProblem>(creator, problem, out executor, out reason);
                    return (succeeded, executor, reason);
                }
            case IOperator<Crossover, RealVector> crossover:
                {
                    ICrossoverExecutor<RealVector>? executor;
                    var succeeded = viaTypedScope
                        ? typed.TryResolve(crossover, out executor, out var reason)
                        : scope.TryResolve<RealVector, BoundedRealVectorSearchSpace, TProblem>(crossover, problem, out executor, out reason);
                    return (succeeded, executor, reason);
                }
            case IOperator<Evaluation, RealVector> evaluator:
                {
                    IEvaluationExecutor<RealVector>? executor;
                    var succeeded = viaTypedScope
                        ? typed.TryResolve(evaluator, out executor, out var reason)
                        : scope.TryResolve<RealVector, BoundedRealVectorSearchSpace, TProblem>(evaluator, problem, out executor, out reason);
                    return (succeeded, executor, reason);
                }
            case IOperator<Mutation, RealVector> mutator:
                {
                    IMutationExecutor<RealVector>? executor;
                    var succeeded = viaTypedScope
                        ? typed.TryResolve(mutator, out executor, out var reason)
                        : scope.TryResolve<RealVector, BoundedRealVectorSearchSpace, TProblem>(mutator, problem, out executor, out reason);
                    return (succeeded, executor, reason);
                }
            case IOperator<Refinement, RealVector> refiner:
                {
                    IRefinementExecutor<RealVector>? executor;
                    var succeeded = viaTypedScope
                        ? typed.TryResolve(refiner, out executor, out var reason)
                        : scope.TryResolve<RealVector, BoundedRealVectorSearchSpace, TProblem>(refiner, problem, out executor, out reason);
                    return (succeeded, executor, reason);
                }
            case IOperator<Replacement, RealVector> replacer:
                {
                    IReplacementExecutor<RealVector>? executor;
                    var succeeded = viaTypedScope
                        ? typed.TryResolve(replacer, out executor, out var reason)
                        : scope.TryResolve<RealVector, BoundedRealVectorSearchSpace, TProblem>(replacer, problem, out executor, out reason);
                    return (succeeded, executor, reason);
                }
            case IOperator<Selection, RealVector> selector:
                {
                    ISelectionExecutor<RealVector>? executor;
                    var succeeded = viaTypedScope
                        ? typed.TryResolve(selector, out executor, out var reason)
                        : scope.TryResolve<RealVector, BoundedRealVectorSearchSpace, TProblem>(selector, problem, out executor, out reason);
                    return (succeeded, executor, reason);
                }
            case IOperator<Termination, RealVector> terminator:
                {
                    ITerminationExecutor<SingleSolutionState<RealVector>>? executor;
                    var succeeded = viaTypedScope
                        ? stateScope.TryResolve(terminator, out executor, out var reason)
                        : scope.TryResolve<RealVector, BoundedRealVectorSearchSpace, TProblem, SingleSolutionState<RealVector>>(terminator, problem, out executor, out reason);
                    return (succeeded, executor, reason);
                }
            case IOperator<Interception<SingleSolutionState<RealVector>>, RealVector> interceptor:
                {
                    IInterceptionExecutor<SingleSolutionState<RealVector>>? executor;
                    var succeeded = viaTypedScope
                        ? stateScope.TryResolve(interceptor, out executor, out var reason)
                        : scope.TryResolve<RealVector, BoundedRealVectorSearchSpace, TProblem, SingleSolutionState<RealVector>>(interceptor, problem, out executor, out reason);
                    return (succeeded, executor, reason);
                }
            default:
                throw new ArgumentOutOfRangeException(nameof(role));
        }
    }

    private static readonly Dictionary<string, IOperator<RealVector>> BoundOperators = new()
    {
        ["Creator"] = new BoundCreator(),
        ["Crossover"] = new BoundCrossover(),
        ["Evaluator"] = new BoundEvaluator(),
        ["Mutator"] = new BoundMutator(),
        ["Refiner"] = new BoundRefiner(),
        ["Replacer"] = new BoundReplacer(),
        ["Selector"] = new BoundSelector(),
        ["Terminator"] = new BoundTerminator(),
        ["Interceptor"] = new BoundInterceptor(),
    };

    private sealed record BoundCreator : StatelessCreator<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
    {
        public override IReadOnlyList<RealVector> Create(int count, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, TestFunctionProblem problem) => [];
    }

    private sealed record BoundCrossover : StatelessCrossover<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
    {
        public override IReadOnlyList<RealVector> Cross(IReadOnlyList<Parents<RealVector>> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, TestFunctionProblem problem) => [];
    }

    private sealed record BoundEvaluator : StatelessEvaluator<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
    {
        public override IReadOnlyList<ObjectiveVector> Evaluate(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, TestFunctionProblem problem) => [];
    }

    private sealed record BoundMutator : StatelessMutator<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
    {
        public override IReadOnlyList<RealVector> Mutate(IReadOnlyList<RealVector> parents, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, TestFunctionProblem problem) => [];
    }

    private sealed record BoundRefiner : StatelessRefiner<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
    {
        public override IReadOnlyList<RealVector> Refine(IReadOnlyList<RealVector> candidates, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, TestFunctionProblem problem) => [];
    }

    private sealed record BoundReplacer : StatelessReplacer<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
    {
        public override IReadOnlyList<EvaluatedCandidate<RealVector>> Replace(IReadOnlyList<EvaluatedCandidate<RealVector>> previousPopulation, IReadOnlyList<EvaluatedCandidate<RealVector>> offspringPopulation, ObjectiveDirections objective, int count, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, TestFunctionProblem problem) => [];
    }

    private sealed record BoundSelector : StatelessSelector<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem>
    {
        public override IReadOnlyList<EvaluatedCandidate<RealVector>> Select(IReadOnlyList<EvaluatedCandidate<RealVector>> population, ObjectiveDirections objective, int count, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, TestFunctionProblem problem) => [];
    }

    private sealed record BoundTerminator : StatelessTerminator<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, SingleSolutionState<RealVector>>
    {
        public override bool IsTerminalState(SingleSolutionState<RealVector> state, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, TestFunctionProblem problem) => false;
    }

    private sealed record BoundInterceptor : StatelessInterceptor<RealVector, BoundedRealVectorSearchSpace, TestFunctionProblem, SingleSolutionState<RealVector>>
    {
        public override SingleSolutionState<RealVector> Transform(SingleSolutionState<RealVector> currentState, SingleSolutionState<RealVector>? previousState, IRandomNumberGenerator random, BoundedRealVectorSearchSpace searchSpace, TestFunctionProblem problem) => currentState;
    }
}
