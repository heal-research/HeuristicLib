namespace HEAL.HeuristicLib.Operators;

/// <summary>An operator that runs operators it declares one after another, each on the result of the one before.</summary>
/// <remarks>
/// Validation then checks each stage at its place in the sequence. A stage may break an invariant that a later stage
/// restores, and a stage that requires a broken invariant is reported.
/// </remarks>
public interface ISequentialOperator : IOperator
{
    /// <summary>The operators in the order they run, which is also the order in which their parameters are declared.</summary>
    /// <remarks>
    /// An operator that runs again on its own result directly follows itself. Two entries stand for any number of
    /// repetitions, because every further one receives the same as the second.
    /// </remarks>
    IReadOnlyList<IOperator> Stages { get; }
}
