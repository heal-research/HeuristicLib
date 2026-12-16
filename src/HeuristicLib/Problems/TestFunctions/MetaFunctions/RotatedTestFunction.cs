using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Numerics;

namespace HEAL.HeuristicLib.Problems.TestFunctions;

/// <summary>Evaluates the inner function at the rotated point <c>R · x</c>.</summary>
public class RotatedTestFunction : MetaTestFunction
{
    public RotatedTestFunction(RealMatrix rotation, ITestFunction inner) : base(inner)
    {
        if (rotation.Rows != rotation.Columns)
            throw new ArgumentException("The rotation matrix must be square.", nameof(rotation));
        if (rotation.Rows != inner.Dimension)
            throw new ArgumentException($"The rotation matrix size ({rotation.Rows}) must match the inner function dimension ({inner.Dimension}).", nameof(rotation));

        Rotation = rotation;
    }

    protected RealMatrix Rotation { get; }
    public override int Dimension => Rotation.Rows;

    public override double Evaluate(RealVector solution) => Inner.Evaluate(Rotation * solution);
}

/// <summary>
/// Evaluates the inner function at the rotated point <c>R · x</c> and transforms its gradient as <c>Rᵀ · ∇f(R · x)</c>.
/// </summary>
public class RotatedGradientTestFunction(RealMatrix rotation, IGradientTestFunction inner) : RotatedTestFunction(rotation, inner), IGradientTestFunction
{
    private readonly RealMatrix transposedRotation = rotation.Transpose();

    protected IGradientTestFunction GradientInner { get; } = inner;

    public RealVector EvaluateGradient(RealVector solution)
    {
        return transposedRotation * GradientInner.EvaluateGradient(Rotation * solution);
    }
}
