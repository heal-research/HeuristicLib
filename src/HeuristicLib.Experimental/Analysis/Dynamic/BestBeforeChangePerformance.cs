using HEAL.HeuristicLib.Algorithms.AutoEC;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Objectives;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Analysis;

/// <summary>The completed epochs and fitted prediction collected during one run.</summary>
/// <remarks>
/// Read the live accumulator after execution has stopped. A completed epoch is published on a later observation or on a result read after the environment advances.
/// The partial current epoch is included only when requested by the analyzer.
/// </remarks>
public sealed class BestBeforeChangePerformance<TCandidate> : IRunResult
{
    private readonly Lock sync = new();
    private readonly List<BestBeforeChangePerformanceEntry<TCandidate>> bestBeforeChange = [];
    private readonly Func<ObjectiveVector, double> objectiveValueSelector;
    private readonly OnlineWeibullCurveModel predictionModel = new(double.NaN);
    private (EvaluatedCandidate<TCandidate> Best, int Epoch)? currentEpochBest;
    private double objectiveValueSum;

    internal BestBeforeChangePerformance(Func<ObjectiveVector, double> objectiveValueSelector, int predictionEpochMultiplier, bool includeCurrentEpoch)
    {
        this.objectiveValueSelector = objectiveValueSelector;
        PredictionEpochMultiplier = predictionEpochMultiplier;
        IncludeCurrentEpoch = includeCurrentEpoch;
    }

    private int PredictionEpochMultiplier { get; }
    private bool IncludeCurrentEpoch { get; }
    private Func<int>? readEpoch;

    private void PublishCompletedEpoch()
    {
        if (currentEpochBest is { } current && readEpoch is not null && current.Epoch < readEpoch())
        {
            Record(current.Best, current.Epoch);
            currentEpochBest = null;
        }
    }

    private BestBeforeChangePerformanceEntry<TCandidate> CurrentEntry((EvaluatedCandidate<TCandidate> Best, int Epoch) current) =>
        new(current.Best.Candidate, current.Best.ObjectiveVector, objectiveValueSelector(current.Best.ObjectiveVector), current.Epoch);


    /// <summary>
    /// The best candidate of each published epoch, in observation order; this is a live view.
    /// </summary>
    public IReadOnlyList<BestBeforeChangePerformanceEntry<TCandidate>> BestBeforeChange
    {
        get
        {
            lock (sync)
            {
                PublishCompletedEpoch();
                return IncludeCurrentEpoch && currentEpochBest is { } current
                    ? [.. bestBeforeChange, CurrentEntry(current)]
                    : bestBeforeChange;
            }
        }
    }

    /// <summary>The mean selected objective value across published epochs, or <see cref="double.NaN"/> before any is published.</summary>
    public double Performance
    {
        get
        {
            lock (sync)
            {
                PublishCompletedEpoch();
                var count = bestBeforeChange.Count;
                var sum = objectiveValueSum;
                if (IncludeCurrentEpoch && currentEpochBest is { } current)
                {
                    count++;
                    sum += objectiveValueSelector(current.Best.ObjectiveVector);
                }
                return count == 0 ? double.NaN : sum / count;
            }
        }
    }

    /// <summary>The fitted performance at the configured horizon, or <see cref="double.NaN"/> before any epoch is published.</summary>
    public double Prediction
    {
        get
        {
            lock (sync)
            {
                PublishCompletedEpoch();
                if (!IncludeCurrentEpoch || currentEpochBest is not { } current)
                    return prediction;
                var model = new OnlineWeibullCurveModel(double.NaN);
                foreach (var entry in bestBeforeChange)
                    model.AddObservation(entry.Epoch, entry.ObjectiveValue);
                model.AddObservation(current.Epoch, objectiveValueSelector(current.Best.ObjectiveVector));
                return model.Predict((current.Epoch + 1) * PredictionEpochMultiplier);
            }
        }
    }
    private double prediction = double.NaN;

    internal void ReadBatch(EvaluationObservation<TCandidate> observation, int epoch, IComparer<ObjectiveVector> comparer, Func<int> readEpoch)
    {
        var batchBest = observation.Candidates
                                   .Zip(observation.ObjectiveVectors, (candidate, objectiveVector) => new EvaluatedCandidate<TCandidate>(candidate, objectiveVector))
                                   .MinBy(evaluated => evaluated.ObjectiveVector, comparer);
        if (batchBest is null)
            return;

        lock (sync)
        {
            this.readEpoch ??= readEpoch;
            if (currentEpochBest is not { } current)
            {
                currentEpochBest = (batchBest, epoch);
                return;
            }

            if (current.Epoch != epoch)
            {
                Record(current.Best, current.Epoch);
                currentEpochBest = (batchBest, epoch);
                return;
            }

            if (comparer.Compare(batchBest.ObjectiveVector, current.Best.ObjectiveVector) < 0)
                currentEpochBest = (batchBest, epoch);
        }
    }

    private void Record(EvaluatedCandidate<TCandidate> best, int epoch)
    {
        var objectiveValue = objectiveValueSelector(best.ObjectiveVector);
        bestBeforeChange.Add(new BestBeforeChangePerformanceEntry<TCandidate>(best.Candidate, best.ObjectiveVector, objectiveValue, epoch));
        objectiveValueSum += objectiveValue;

        predictionModel.AddObservation(epoch, objectiveValue);
        prediction = predictionModel.Predict((epoch + 1) * PredictionEpochMultiplier);
    }
}
