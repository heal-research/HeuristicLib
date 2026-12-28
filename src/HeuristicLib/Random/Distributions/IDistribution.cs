namespace HEAL.HeuristicLib;

public interface IDistribution<out T>
{
    T Sample(IRandomNumberGenerator random);
}
