using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

/// <summary>
/// Transforms the input or output of an inner test function.
/// </summary>
/// <remarks>
/// The bounds and the objective direction stay those of the inner function, even where the transformed input leaves the
/// inner function's domain.
/// </remarks>
public abstract class MetaTestFunction : ITestFunction
{
    protected ITestFunction Inner { get; }
    protected MetaTestFunction(ITestFunction inner)
    {
        Inner = inner;
    }

    public virtual int Dimension => Inner.Dimension;
    public RealVector Min => Inner.Min;
    public RealVector Max => Inner.Max;
    public ObjectiveDirection Objective => Inner.Objective;

    public abstract double Evaluate(RealVector solution);
}
