namespace HEAL.HeuristicLib.Execution;

public interface ITriggerExecutor : IExecutionNode
{
    /// <summary>Checks once for this iteration, advancing the trigger even when it returns false.</summary>
    bool IsDue();
}
