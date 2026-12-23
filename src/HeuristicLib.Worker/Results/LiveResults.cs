namespace HEAL.HeuristicLib.Worker;

/// <summary>The results of one run, which can be read while the run writes them.</summary>
/// <param name="tables">The results that grow during the run.</param>
/// <param name="values">Reads the results that the run replaces.</param>
internal sealed class LiveResults(ValueArray<LiveTable> tables, Func<ValueArray<ResultValue>> values)
{
    public ValueArray<LiveTable> Tables => tables;

    public ValueArray<ResultValue> Values => values();
}
