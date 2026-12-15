using HEAL.HeuristicLib.Data;
using HEAL.HeuristicLib.Encodings.SymbolicExpressions;
using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Problems.MachineLearning;
using HEAL.HeuristicLib.Random;

namespace HEAL.HeuristicLib.Problems.Dynamic.Regression;

/// <summary>
/// Changes the target expression over a fixed input design, replacing all labels at each epoch boundary.
/// </summary>
/// <remarks>
/// The instance defines a repeating concept sequence, starting with index zero. Repeat an index to hold a
/// concept for several epochs; supply one target for a stationary control. Inputs and realized additive noise
/// are reused across epochs, so changes in loss isolate target changes rather than resampling. Returning to a target
/// restores the same dataset. This is an explicit concept sequence, not an implementation of a published generator.
/// Linear scaling is disabled so coefficient changes remain part of the optimization task.
/// </remarks>
public sealed class ConceptDriftSymbolicRegressionProblem
    : DynamicRegressionProblem<ConceptDriftSymbolicRegressionProblem, ExpressionTree, ExpressionTreeSearchSpace>
{
    private SymbolicRegressionProblem currentProblem;

    public ConceptDriftSymbolicRegressionProblem(
        DynamicRegressionInstance instance,
        IRegressionMetric predictionMetric,
        ExpressionTreeSearchSpace searchSpace,
        IEpochSchedule? epochSchedule = null,
        UpdatePolicy updatePolicy = UpdatePolicy.AfterEachEvaluation)
        : base(new ObjectiveDirections([predictionMetric.Direction], new SingleObjectiveComparer(predictionMetric.Direction)),
            searchSpace, RandomNumberGenerator.Create(0), epochSchedule, updatePolicy)
    {
        Instance = instance;
        PredictionMetrics = [predictionMetric];
        currentProblem = CreateProblem(0);
    }

    public DynamicRegressionInstance Instance { get; }
    public int CurrentConceptIndex { get; private set; }
    public int CurrentTargetIndex => Instance.ConceptSequence[CurrentConceptIndex];
    public ExpressionTree CurrentTarget => Instance.Targets[CurrentTargetIndex];
    public override RegressionData CurrentData => currentProblem.TrainingData;
    public override ImmutableArray<IRegressionMetric> PredictionMetrics { get; }

    protected override ObjectiveVector Evaluate(ExpressionTree candidate, IRandomNumberGenerator random, int epoch) =>
        currentProblem.Evaluate(candidate);

    protected override void Update()
    {
        var nextIndex = (CurrentConceptIndex + 1) % Instance.ConceptSequence.Count;
        var nextProblem = CreateProblem(nextIndex);
        currentProblem = nextProblem;
        CurrentConceptIndex = nextIndex;
    }

    private SymbolicRegressionProblem CreateProblem(int conceptIndex)
    {
        var inputs = Instance.Inputs;
        var values = new double[inputs.RowCount];
        Instance.Targets[Instance.ConceptSequence[conceptIndex]].Evaluate(inputs, values);
        for (var i = 0; i < values.Length; i++)
            values[i] += Instance.Noise[i];
        var data = new RegressionData(inputs, Series<double>.FromOwnedArray("y", values));
        return new SymbolicRegressionProblem(data, PredictionMetrics[0], SearchSpace);
    }
}
