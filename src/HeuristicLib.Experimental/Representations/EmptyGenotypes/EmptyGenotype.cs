namespace HEAL.HeuristicLib.EmptyGenotypes;

public record EmptyGenotype
{
    public static readonly EmptyGenotype Instance = new();
    private EmptyGenotype() { }
}
