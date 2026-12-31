namespace HEAL.HeuristicLib.Numerics.AutomaticDifferentiation;

/// <summary>A function of its parameters that gives one number for each of a fixed set of rows.</summary>
internal interface IDifferentiableFunction : IDisposable
{
    int ParameterCount { get; }

    int RowCount { get; }

    void Evaluate(ReadOnlySpan<double> parameters, Span<double> outputs);

    /// <param name="parameters">The parameters.</param>
    /// <param name="outputs">Receives one number for each row.</param>
    /// <param name="jacobian">Receives the derivatives, first those of all rows by the first parameter.</param>
    void EvaluateWithJacobian(ReadOnlySpan<double> parameters, Span<double> outputs, Span<double> jacobian);
}
