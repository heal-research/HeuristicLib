using System.Collections.Concurrent;
using HEAL.HeuristicLib.Encodings.Permutations;
using HEAL.HeuristicLib.Encodings.RealVectors;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems;
using HEAL.HeuristicLib.Problems.MachineLearning;
using HEAL.HeuristicLib.Problems.TestFunctions;
using HEAL.HeuristicLib.Problems.TestFunctions.BBoB;
using HEAL.HeuristicLib.Problems.TravelingSalesman;
using HEAL.HeuristicLib.Random;
using RastriginFunction = HEAL.HeuristicLib.Problems.TestFunctions.RastriginFunction;
using SphereFunction = HEAL.HeuristicLib.Problems.TestFunctions.SphereFunction;

namespace HEAL.HeuristicLib.PythonInterop;

public class ProblemGeneration
{
    public delegate double[] CustomFunc(RealVector solution);

    private static readonly ConcurrentDictionary<string, FileData<ITravelingSalesmanProblemData>> TSPCache = [];

    private static readonly ConcurrentDictionary<(string, double), FileData<RegressionData>> SymRegCache = [];

    public static TravelingSalesmanProblem CreateTravellingSalesmanProblem(string file)
    {
        var path = Path.GetFullPath(file);
        var cdata = ReadCached<string, ITravelingSalesmanProblemData>(TSPCache, path, path, () =>
        {
            var t = TsplibTspInstanceProvider.LoadData(path);

            return t.Distances != null || (t.Coordinates?.Length ?? 0) <= 1000 ? t.ToDistanceMatrixData() : t.ToCoordinatesData();
        });

        return new TravelingSalesmanProblem(cdata);
    }

    public static SymbolicRegressionProblem CreateSymbolicRegressionProblem(string file, SymRegExperimentParameters parameters)
    {
        var path = Path.GetFullPath(file);
        var data = ReadCached(SymRegCache, (path, parameters.TrainingSplit), path, () => PythonRegressionData.ReadCsv(path, parameters.TrainingSplit));
        var operations = new OperationSymbol[]
        {
            Symbols.Addition,
            Symbols.Subtraction,
            Symbols.Multiplication,
            Symbols.Division,
            Symbols.SquareRoot,
            Symbols.Logarithm
        };
        var constant = new EvolvableConstantSymbol(
            new UniformDoubleDistribution(-20.0, 20.0),
            new ChooseNumericPerturbation(
            [
                (new AdditiveNumericPerturbation(new NormalDoubleDistribution(0.0, 1.0)), 0.5),
                (new MultiplicativeNumericPerturbation(new NormalDoubleDistribution(0.0, 0.03)), 0.5)
            ]));
        var searchSpace = new ExpressionTreeSearchSpace(
            parameters.TreeLength,
            parameters.TreeDepth,
            operations,
            data.Inputs.Columns.Select(column => column.Name).ToArray(),
            [constant]);

        return new SymbolicRegressionProblem(
            data,
            Metrics.RMSE.ToFinite(),
            ExpressionMetrics.Length,
            searchSpace,
            parameters.UseLinearScaling);
    }

    public static TestFunctionProblem CreateTestFunctionProblem(int function, int dimension, int instance) => new(BBoBSuite.GetProblem(function, dimension, instance));

    public static MultiObjectiveTestFunctionProblem SphereRastriginProblem(int dimensions, double min, double max, double shift)
    {
        var testFunction = new CombinedGradientTestFunction(
            new ShiftedGradientTestFunction(-shift, new SphereFunction(dimensions)),
            new RastriginFunction(dimensions));
        var encoding = new BoundedRealVectorSearchSpace(dimensions, min, max);
        var prob = new MultiObjectiveTestFunctionProblem(testFunction, encoding);

        return prob;
    }

    public static MultiObjectiveTravellingSalesmanProblem CreateMultiObjectiveRealVectorTravellingSalesmanProblem(params string[] files) => new(files.Select(CreateTravellingSalesmanProblem).ToArray());

    public class PythonProblem(CustomFunc cfunc, int dimensions, double min, double max, bool[] maximization)
        : RealVectorProblem<PythonProblem>(MultiObjective.Create(maximization), new BoundedRealVectorSearchSpace(dimensions, min, max))
    {
        public override ObjectiveVector Evaluate(RealVector solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            var objectives = cfunc(solution) ?? throw new InvalidOperationException("The objective function returned null.");
            if (objectives.Length != Objective.Directions.Length)
                throw new InvalidOperationException($"The objective function returned {objectives.Length} objectives, expected {Objective.Directions.Length}.");

            return objectives;
        }
    }

    public static MultiObjectiveTestFunctionProblem CreateZdt(int number, int dim)
    {
        return (number switch
        {
            1 => new Zdt1(dim).AsProblem(),
            2 => new Zdt2(dim).AsProblem(),
            3 => new Zdt3(dim).AsProblem(),
            4 => new Zdt4(dim).AsProblem(),
            6 => new Zdt6(dim).AsProblem(),
            _ => throw new ArgumentException($"Invalid ZDT function number: {number}")
        });
    }

    public class MultiObjectiveTravellingSalesmanProblem(TravelingSalesmanProblem[] tsps) :
        RealVectorProblem<MultiObjectiveTravellingSalesmanProblem>(MultiObjective.Create(tsps.Select(_ => false).ToArray()),
            new BoundedRealVectorSearchSpace(
                tsps.Max(x => x.ProblemData.NumberOfCities),
                [0.0], [1.0]))
    {
        private readonly TravelingSalesmanProblem[] tsps = tsps.ToArray();

        public override ObjectiveVector Evaluate(RealVector solution, IRandomNumberGenerator random, CancellationToken cancellationToken = default)
        {
            return tsps.Select(problem => EvaluateSolutionFromRealVector(problem, solution, random, cancellationToken)[0]).ToArray();
        }

        private static ObjectiveVector EvaluateSolutionFromRealVector(TravelingSalesmanProblem problem, RealVector solution, IRandomNumberGenerator random, CancellationToken cancellationToken)
        {
            var p = new Permutation(Enumerable.Range(0, problem.ProblemData.NumberOfCities).OrderBy(x => solution[x]));

            return problem.Evaluate(p, random, cancellationToken);
        }
    }

    // Runs over an unchanged file share its data. A file that was written since the last read is read again.
    private static TData ReadCached<TKey, TData>(ConcurrentDictionary<TKey, FileData<TData>> cache, TKey key, string file, Func<TData> read)
        where TKey : notnull
    {
        var (lastWrite, length) = ReadFileVersion(file);

        return cache.AddOrUpdate(
            key,
            _ => new FileData<TData>(lastWrite, length, read()),
            (_, cached) => cached.LastWrite == lastWrite && cached.Length == length ? cached : new FileData<TData>(lastWrite, length, read())).Data;
    }

    private static (DateTime LastWrite, long Length) ReadFileVersion(string file)
    {
        var info = new FileInfo(file);
        if (info.LinkTarget is null)
            return (info.LastWriteTimeUtc, info.Length);

        // The properties of a symbolic link do not change with the file it refers to. Opening the link lets the operating
        // system find that file, also when the link is relative and its directory is a link itself.
        using var handle = File.OpenHandle(file, share: FileShare.ReadWrite | FileShare.Delete);
        return (File.GetLastWriteTimeUtc(handle), RandomAccess.GetLength(handle));
    }

    private sealed record FileData<TData>(DateTime LastWrite, long Length, TData Data);
}
