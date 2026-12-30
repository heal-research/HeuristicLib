using HEAL.HeuristicLib.Numerics;
using HEAL.HeuristicLib.RealVectors;
using HEAL.HeuristicLib.TestFunctions;

namespace HEAL.HeuristicLib.DynamicProblems;

/// <remarks>
/// Each update multiplies the rotation on the left by a random rotation in one plane. The composition is not
/// reorthogonalized, so rounding errors accumulate and the rotation drifts slowly away from orthogonality over many
/// updates. A seed reproduces the same states and scores within one version. A version that changes the order of the
/// floating-point operations can change seeded rotations and scores in their last digits, and the difference can grow
/// over the epochs of a run.
/// </remarks>
public class DynamicTestFunctionProblem : DynamicProblem<DynamicTestFunctionProblem, RealVector, BoundedRealVectorSearchSpace>
{
    private readonly TestFunctionProblem problem;

    public DynamicTestFunctionProblem(IRandomNumberGenerator environmentRandom,
                                      TestFunctionProblem problem,
                                      IEpochSchedule? epochSchedule = null,
                                      UpdatePolicy updatePolicy = UpdatePolicy.AfterEachEvaluation) : base(problem.Objective, problem.SearchSpace,
        environmentRandom, epochSchedule ?? new EvaluationCountSchedule(int.MaxValue), updatePolicy)
    {
        this.problem = problem;
        var length = problem.SearchSpace.Length;
        CurrentState = new State(RealVector.Repeat(0.0, length), RealMatrix.Identity(length), RealVector.Repeat(1.0, length), 1);
    }

    public State CurrentState { get; private set; }
    public required DeviationSigmas DeviationSigma { get; init; }

    protected override ObjectiveVector Evaluate(RealVector solution, IRandomNumberGenerator random, int epoch) =>
        Evaluate(solution, random, epoch, CancellationToken.None);

    protected override ObjectiveVector Evaluate(
        RealVector solution, IRandomNumberGenerator random, int epoch, CancellationToken cancellationToken)
    {
        var state = CurrentState;
        var transformed = (state.Rotation * solution * state.InputScaling) + state.Shift;
        var res = problem.Evaluate(transformed, random, cancellationToken);
        var outputScaling = state.OutputScaling;

        return new ObjectiveVector(res.Select(x => x * outputScaling));
    }

    protected override void Update()
    {
        // The draw order (shift, rotation, input scaling, output scaling) determines the seeded trajectory.
        var shift = RealVector.FromOwnedArray(CurrentState.Shift
            .Select(x => x + EnvironmentRandom.NextNormal(sigma: DeviationSigma.ShiftStrength))
            .ToArray());
        var rot = RandomRotationMatrix(CurrentState.Rotation, EnvironmentRandom,
            EnvironmentRandom.NextNormal(sigma: DeviationSigma.RotationStrength));
        var inScale = RealVector.FromOwnedArray(CurrentState.InputScaling
            .Select(x => x + EnvironmentRandom.NextNormal(sigma: DeviationSigma.InputScalingStrength))
            .ToArray());
        var outScale = CurrentState.OutputScaling +
                       EnvironmentRandom.NextNormal(sigma: DeviationSigma.OutputScalingStrength);
        CurrentState = new State(shift, rot, inScale, outScale);

        // The scaling factors may become zero or negative; this intentionally increases the dynamics.
    }

    // A standard normal draw can be exactly zero, so all components can be zero. Such a vector has no direction and
    // would normalize to NaN, so it is drawn again.
    private static double[] RandomUnitVector(int n, IRandomNumberGenerator rng)
    {
        var v = new double[n];
        double norm;
        do
        {
            norm = 0;
            for (var i = 0; i < n; i++)
            {
                v[i] = rng.NextNormal();
                norm += v[i] * v[i];
            }
        } while (norm == 0);

        norm = Math.Sqrt(norm);
        for (var i = 0; i < n; i++)
        {
            v[i] /= norm;
        }

        return v;
    }

    private static double[] Orthogonalize(double[] v, double[] against)
    {
        var dot = 0.0;
        for (var i = 0; i < v.Length; i++)
        {
            dot += v[i] * against[i];
        }

        for (var i = 0; i < v.Length; i++)
        {
            v[i] -= dot * against[i];
        }

        return v;
    }

    private static RealMatrix RandomRotationMatrix(RealMatrix rot, IRandomNumberGenerator rng, double theta)
    {
        var n = rot.Rows;
        // A proper rotation needs a plane. In one dimension the identity is the only rotation.
        if (n < 2)
            return rot;

        double[] u, v;
        double norm;
        do
        {
            norm = 0;
            u = RandomUnitVector(n, rng);
            v = RandomUnitVector(n, rng);
            v = Orthogonalize(v, u);
            for (var i = 0; i < n; i++)
            {
                norm += v[i] * v[i];
            }

            norm = Math.Sqrt(norm);
        } while (norm < 1e-8);

        for (var i = 0; i < n; i++)
        {
            v[i] /= norm;
        }

        var cos = Math.Cos(theta);
        var sin = Math.Sin(theta);

        // The plane rotation is P = I + c (u u^T + v v^T) + sin (v u^T - u v^T) with c = cos - 1; it turns u towards v.
        // With a = u^T R and b = v^T R, P R = R + u (c a - sin b) + v (c b + sin a): only the projections of each
        // column onto the plane change, so the composition takes O(n^2) instead of a dense O(n^3) product.
        var alongU = new double[n];
        var alongV = new double[n];
        for (var k = 0; k < n; k++)
        {
            for (var j = 0; j < n; j++)
            {
                var element = rot[k, j];
                alongU[j] += u[k] * element;
                alongV[j] += v[k] * element;
            }
        }

        // The projections become the changes along u and v, so the result is written row by row.
        for (var j = 0; j < n; j++)
        {
            var projectionU = alongU[j];
            var projectionV = alongV[j];
            alongU[j] = (cos - 1) * projectionU - sin * projectionV;
            alongV[j] = (cos - 1) * projectionV + sin * projectionU;
        }

        var result = new double[n * n];
        for (var i = 0; i < n; i++)
        {
            var ui = u[i];
            var vi = v[i];
            for (var j = 0; j < n; j++)
            {
                result[(i * n) + j] = rot[i, j] + alongU[j] * ui + alongV[j] * vi;
            }
        }

        return RealMatrix.FromOwnedArray(n, n, result);
    }

    /// <summary>
    /// One environment: a candidate x is scored as the output scaling times f(InputScaling ⊙ (Rotation x) + Shift).
    /// </summary>
    /// <remarks>
    /// An update replaces the state, so a retained state keeps describing the environment it was read from.
    /// </remarks>
    public sealed class State(RealVector Shift, RealMatrix Rotation, RealVector InputScaling, double OutputScaling)
    {
        public RealVector Shift { get; init; } = Shift;
        public RealMatrix Rotation { get; init; } = Rotation;
        public RealVector InputScaling { get; init; } = InputScaling;
        public double OutputScaling { get; init; } = OutputScaling;
    }

    public record DeviationSigmas(
        double ShiftStrength,
        double RotationStrength,
        double InputScalingStrength,
        double OutputScalingStrength);
}
