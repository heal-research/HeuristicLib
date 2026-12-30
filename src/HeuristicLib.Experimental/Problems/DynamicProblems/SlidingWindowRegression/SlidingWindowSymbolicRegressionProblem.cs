using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.SymbolicRegression;

namespace HEAL.HeuristicLib.DynamicProblems;

public class SlidingWindowSymbolicRegressionProblem
    : DynamicProblem<SlidingWindowSymbolicRegressionProblem, ExpressionTree, ExpressionTreeSearchSpace>
{
    private readonly SymbolicRegressionProblem innerProblem;
    private SymbolicRegressionProblem windowProblem;

    public SlidingWindowSymbolicRegressionProblem(SymbolicRegressionProblem problem, int windowStart = 0, int windowLength = 100, int stepSize = 10, IEpochSchedule? epochSchedule = null, UpdatePolicy updatePolicy = UpdatePolicy.AfterEachEvaluation)
        : base(problem.Objective, problem.SearchSpace, RandomNumberGenerator.Create(0), epochSchedule ?? new EvaluationCountSchedule(int.MaxValue), updatePolicy)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(windowStart);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowLength);
        ArgumentOutOfRangeException.ThrowIfNegative(stepSize);

        innerProblem = problem;
        windowProblem = problem;
        StepSize = stepSize;
        WindowLength = windowLength;
        CurrentState = (windowStart, windowStart + windowLength);
        RebuildWindowData();
    }

    public int StepSize { get; }
    public int WindowLength { get; }

    public (int StartIndex, int EndIndex) CurrentState { get; private set; }

    protected override ObjectiveVector Evaluate(ExpressionTree solution, IRandomNumberGenerator random, int epoch) =>
        Evaluate(solution, random, epoch, CancellationToken.None);

    protected override ObjectiveVector Evaluate(
        ExpressionTree solution, IRandomNumberGenerator random, int epoch, CancellationToken cancellationToken) =>
        windowProblem.Evaluate(solution, random, cancellationToken);

    protected override void Update()
    {
        CurrentState = (CurrentState.StartIndex + StepSize, CurrentState.EndIndex + StepSize);
        RebuildWindowData();
    }

    private void RebuildWindowData()
    {
        var source = innerProblem.TrainingData;
        var rowCount = source.RowCount;
        var start = CurrentState.StartIndex;
        var rows = new int[CurrentState.EndIndex - start];
        for (var k = 0; k < rows.Length; k++)
        {
            var row = (start + k) % rowCount;
            rows[k] = row < 0 ? row + rowCount : row;
        }

        var inputColumns = source.Inputs.Columns
            .OfType<Series<double>>()
            .Where(series => series.IsScalar)
            .Select(series => SelectRows(series, rows))
            .ToArray();
        var target = SelectRows(source.Target, rows);

        // Without columns, the data frame cannot take the number of rows from them.
        var inputs = inputColumns.Length > 0
            ? new DataFrame(inputColumns)
            : new DataFrame(rows.Length);
        var windowData = new RegressionData(inputs, target);
        windowProblem = new SymbolicRegressionProblem(windowData, innerProblem.PredictionMetrics, innerProblem.ExpressionMetrics, innerProblem.SearchSpace, innerProblem.UseLinearScaling, innerProblem.Objective.TotalOrderComparer);
    }

    private static Series<double> SelectRows(Series<double> source, IReadOnlyList<int> rows)
    {
        var sourceValues = source.GetValues().Span;
        var selectedValues = new double[rows.Count];
        for (var i = 0; i < rows.Count; i++)
            selectedValues[i] = sourceValues[rows[i]];

        return Series<double>.FromOwnedArray(source.Name, selectedValues);
    }
}
