namespace HEAL.HeuristicLib.TravelingSalesman;

public interface ITravelingSalesmanProblemData
{
    int NumberOfCities { get; }
    double GetDistance(int fromCity, int toCity);
}
