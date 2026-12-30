namespace HEAL.HeuristicLib.Interop.TreeSearchLib;

public interface IDecisionResolver<out T, in TM>
{
    T Resolve(IEnumerable<TM> choices);
}
