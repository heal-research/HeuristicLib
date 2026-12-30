namespace HEAL.HeuristicLib.MachineLearning;

public sealed class RegressionData : SupervisedData<double>
{
    /// <exception cref="ArgumentException">
    /// The target does not have one number per row, or the inputs have another number of rows.
    /// </exception>
    public RegressionData(DataFrame inputs, Series<double> target)
        : base(inputs, target)
    {
        if (!target.IsScalar)
        {
            throw new ArgumentException(
                $"The target '{target.Name}' must have one number per row, but has an array of shape {target.ValueShape}.",
                nameof(target));
        }
    }
}
