using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Problems.Dynamic;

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
        var rot = new double[problem.SearchSpace.Length, problem.SearchSpace.Length];
        var shift = new double[problem.SearchSpace.Length];
        var inputScaling = new double[problem.SearchSpace.Length];
        for (var i = 0; i < problem.SearchSpace.Length; i++)
        {
            rot[i, i] = 1.0;
            inputScaling[i] = 1.0;
        }

        CurrentState = new State(shift, rot, inputScaling, 1);
    }

    public State CurrentState { get; private set; }
    public required DeviationSigmas DeviationSigma { get; init; }

    protected override ObjectiveVector Evaluate(RealVector solution, IRandomNumberGenerator random, int epoch)
    {
        solution = RealVector.FromOwnedArray(RotatedTestFunction.Rotate(CurrentState.Rotation, solution));
        solution *= RealVector.Create(CurrentState.InputScaling);
        solution += RealVector.Create(CurrentState.Shift);
        var res = problem.Evaluate(solution, random);
        var currentStateOutputScaling = CurrentState.OutputScaling;

        return new ObjectiveVector(res.Select(x => x * currentStateOutputScaling));
    }

    protected override void Update()
    {
        var shift = CurrentState.Shift
                                .Select(x => x + EnvironmentRandom.NextNormal(sigma: DeviationSigma.ShiftStrength))
                                .ToArray();
        var rot = RandomRotationMatrix(CurrentState.Rotation, EnvironmentRandom,
            EnvironmentRandom.NextNormal(sigma: DeviationSigma.RotationStrength));
        var inScale = CurrentState.InputScaling
            .Select(x => x + EnvironmentRandom.NextNormal(sigma: DeviationSigma.InputScalingStrength))
            .ToArray();
        var outScale = CurrentState.OutputScaling +
                       EnvironmentRandom.NextNormal(sigma: DeviationSigma.OutputScalingStrength);
        CurrentState = new State(shift, rot, inScale, outScale);

        // The scaling factors may become zero or negative; this intentionally increases the dynamics.
    }

    private static double[] RandomUnitVector(int n, IRandomNumberGenerator rng)
    {
        var v = new double[n];
        var norm = 0.0;

        for (var i = 0; i < n; i++)
        {
            v[i] = rng.NextNormal();
            norm += v[i] * v[i];
        }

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

    private static double[,] Multiply(double[,] a, double[,] b)
    {
        var n = a.GetLength(0);
        var c = new double[n, n];
        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                for (var k = 0; k < n; k++)
                {
                    c[i, j] += a[i, k] * b[k, j];
                }
            }
        }

        return c;
    }

    private static double[,] RandomRotationMatrix(double[,] rot, IRandomNumberGenerator rng, double theta)
    {
        var n = rot.GetLength(0);
        // A proper rotation needs a plane. In one dimension the identity is the only rotation.
        if (n < 2)
            return (double[,])rot.Clone();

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

        var p = new double[n, n];

        for (var i = 0; i < n; i++)
        {
            p[i, i] = 1.0;
        }

        for (var i = 0; i < n; i++)
        {
            for (var j = 0; j < n; j++)
            {
                p[i, j] += (cos - 1) * (u[i] * u[j] + v[i] * v[j])
                           + sin * (v[i] * u[j] - u[i] * v[j]);
            }
        }

        return Multiply(p, rot);
    }

    public sealed class State(double[] Shift, double[,] Rotation, double[] InputScaling, double OutputScaling)
    {
        public double[] Shift { get; init; } = Shift;
        public double[,] Rotation { get; init; } = Rotation;
        public double[] InputScaling { get; init; } = InputScaling;
        public double OutputScaling { get; init; } = OutputScaling;
    }

    public record DeviationSigmas(
        double ShiftStrength,
        double RotationStrength,
        double InputScalingStrength,
        double OutputScalingStrength);
}
