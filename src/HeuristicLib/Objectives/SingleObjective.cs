namespace HEAL.HeuristicLib;

public static class SingleObjective
{
    public static readonly ObjectiveDirections Minimize = new([ObjectiveDirection.Minimize], new SingleObjectiveComparer(ObjectiveDirection.Minimize));
    public static readonly ObjectiveDirections Maximize = new([ObjectiveDirection.Maximize], new SingleObjectiveComparer(ObjectiveDirection.Maximize));

    public static ObjectiveDirections Create(ObjectiveDirection direction) => direction switch
    {
        ObjectiveDirection.Minimize => Minimize,
        ObjectiveDirection.Maximize => Maximize,
        _ => throw new InvalidOperationException($"Unsupported objective direction: {direction}.")
    };

    extension(ObjectiveDirections objectives)
    {
        public ObjectiveDirections WithSingleObjective() => Create(objectives.Directions.Single());
    }
}
