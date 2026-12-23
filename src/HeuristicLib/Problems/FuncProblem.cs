using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Random;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems;

public static class FuncProblem
{
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(Func<TCandidate, double> evaluateFunc, TSearchSpace encoding, ObjectiveDirections objective) where TSearchSpace : class, ISearchSpace<TCandidate> => new(evaluateFunc, encoding, objective);

    /// <summary>Creates a problem from a function that returns one value for each objective, such as an array.</summary>
    public static FuncProblem<TCandidate, TSearchSpace> Create<TCandidate, TSearchSpace>(Func<TCandidate, ObjectiveVector> evaluateFunc, TSearchSpace encoding, ObjectiveDirections objective) where TSearchSpace : class, ISearchSpace<TCandidate> => new(evaluateFunc, encoding, objective);
}

public class FuncProblem<TCandidate, TSearchSpace> : SingleSolutionProblem<FuncProblem<TCandidate, TSearchSpace>, TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    public FuncProblem(Func<TCandidate, ObjectiveVector> evaluateFunc, TSearchSpace searchSpace, ObjectiveDirections objective) : base(objective, searchSpace)
    {
        EvaluateFunc = evaluateFunc;
    }

    public FuncProblem(Func<TCandidate, double> evaluateFunc, TSearchSpace searchSpace, ObjectiveDirections objective) : base(objective, searchSpace)
    {
        EvaluateFunc = sol => evaluateFunc(sol);
    }

    public FuncProblem(Func<TCandidate, double[]> evaluateFunc, TSearchSpace searchSpace, ObjectiveDirections objective) : base(objective, searchSpace)
    {
        EvaluateFunc = sol => evaluateFunc(sol);
    }

    private Func<TCandidate, ObjectiveVector> EvaluateFunc { get; }

    public override ObjectiveVector Evaluate(TCandidate candidate, IRandomNumberGenerator random, CancellationToken cancellationToken = default) => EvaluateFunc(candidate);
}
