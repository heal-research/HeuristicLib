namespace HEAL.HeuristicLib.Execution;

/// <summary>The search space and problem of a planned run whose algorithm is still to be chosen.</summary>
/// <remarks>
/// An algorithm declares the search state it produces, so a configuration catalog completes the
/// <see cref="ExecutionSignature"/> for each algorithm that it considers.
/// </remarks>
public readonly record struct ProblemSignature(Type SearchSpace, Type Problem)
{
    public static ProblemSignature For<TSearchSpace, TProblem>() => new(typeof(TSearchSpace), typeof(TProblem));

    public override string ToString() => ExecutionSignature.Describe(SearchSpace, Problem);
}
