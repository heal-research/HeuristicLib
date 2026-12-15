using HEAL.HeuristicLib.Algorithms;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Operators.Interceptors;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems.Dynamic;

public sealed record ReevaluationInterceptor<TCandidate, TSearchSpace, TProblem, TSearchState>
    : Interceptor<TCandidate, TSearchSpace, TProblem, TSearchState>
    where TSearchState : PopulationState<TCandidate>
    where TSearchSpace : class, ISearchSpace<TCandidate>
    where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace>
{
    public IEvaluator<TCandidate> Evaluator { get; init; }
    public TProblem SourceProblem { get; init; }

    /// <summary>Optionally refines survivors against the new environment before reevaluating and retaining them.</summary>
    public IRefiner<TCandidate>? Refiner { get; init; }

    public ReevaluationInterceptor(IEvaluator<TCandidate> evaluator, TProblem sourceProblem)
    {
        Evaluator = evaluator;
        SourceProblem = sourceProblem;
    }

    public override ExecutionFactory<InterceptorExecution<TCandidate, TSearchSpace, TProblem, TSearchState>> CreateExecutionFactory()
    {
        var state = new ExecutionState(SourceProblem.CurrentEpoch);
        return scope => new Execution(scope.Resolve<TCandidate, TSearchSpace, TProblem>(Evaluator),
            scope.ResolveOptional<TCandidate, TSearchSpace, TProblem>(Refiner), SourceProblem, state);
    }

    private sealed class ExecutionState(int initialEpoch)
    {
        private int consumedEpoch = initialEpoch;

        public bool ConsumeReevaluationRequest(int epoch) => Interlocked.Exchange(ref consumedEpoch, epoch) != epoch;
    }

    private sealed class Execution(IEvaluatorExecution<TCandidate, TSearchSpace, TProblem> evaluator,
        IRefinerExecution<TCandidate, TSearchSpace, TProblem>? refiner, TProblem sourceProblem, ExecutionState state)
        : InterceptorExecution<TCandidate, TSearchSpace, TProblem, TSearchState>
    {
        public override TSearchState Transform(TSearchState currentState, TSearchState? previousState, IRandomNumberGenerator random, TSearchSpace searchSpace, TProblem problem)
        {
            if (!state.ConsumeReevaluationRequest(sourceProblem.CurrentEpoch))
            {
                return currentState;
            }

            IReadOnlyList<TCandidate> candidates = currentState.Population.Candidates.ToArray();
            if (refiner is not null)
                candidates = refiner.Refine(candidates, random, searchSpace, problem);
            var objectiveVectors = evaluator.Evaluate(candidates, random, searchSpace, problem);
            return currentState with { Population = Population.From(candidates.ToEvaluated(objectiveVectors)) };
        }
    }
}

public static class ReevaluationInterceptor
{
    public static ReevaluationInterceptor<TCandidate, TSearchSpace, TProblem, TSearchState> Create<TCandidate, TSearchSpace, TProblem, TSearchState>(IEvaluator<TCandidate> evaluator, TProblem sourceProblem)
        where TSearchState : PopulationState<TCandidate>
        where TSearchSpace : class, ISearchSpace<TCandidate>
        where TProblem : DynamicProblem<TProblem, TCandidate, TSearchSpace> =>
        new(evaluator, sourceProblem);
}
