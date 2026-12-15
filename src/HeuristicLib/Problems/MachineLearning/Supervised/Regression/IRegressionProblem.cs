using HEAL.HeuristicLib.MachineLearning;
using HEAL.HeuristicLib.SearchSpaces;

namespace HEAL.HeuristicLib.Problems.MachineLearning;

/// <summary>Exposes the regression training data currently used by a problem.</summary>
/// <remarks>Dynamic implementations return the active environment's data. Consumers read it for each operation,
/// rather than retaining the dataset from the beginning of a run.</remarks>
public interface IRegressionProblem<TCandidate, out TSearchSpace> : IProblem<TCandidate, TSearchSpace>
    where TSearchSpace : class, ISearchSpace<TCandidate>
{
    RegressionData TrainingData { get; }
}
