namespace HEAL.HeuristicLib.Objectives;

public static class ObjectiveVectorBuilder
{
    public static ObjectiveVector Create(ReadOnlySpan<double> values) => new(values);
}
