namespace HEAL.HeuristicLib;

public static class ObjectiveVectorBuilder
{
    public static ObjectiveVector Create(ReadOnlySpan<double> values) => new(values);
}
