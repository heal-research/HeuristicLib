using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.Samples.StandardProblems;

public enum FunctionName
{
    Ackley,
    Griewank,
    Rastrigin,
    Rosenbrock,
    Sphere
}

/// <summary>Selects a function to minimize, as a job sends it.</summary>
public sealed record TestFunctionData(FunctionName Function, int Dimension)
{
    public ITestFunction CreateFunction()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Dimension);
        return Function switch
        {
            FunctionName.Ackley => new AckleyFunction(Dimension),
            FunctionName.Griewank => new GriewankFunction(Dimension),
            FunctionName.Rastrigin => new RastriginFunction(Dimension),
            FunctionName.Rosenbrock => new RosenbrockFunction(Dimension),
            FunctionName.Sphere => new SphereFunction(Dimension),
            _ => throw new ArgumentException($"Unknown function '{Function}'.")
        };
    }
}
