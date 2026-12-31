namespace HEAL.HeuristicLib.SymbolicRegression;

/// <summary>Which of the possible symbols a random expansion prefers. It never prevents the only possible ones.</summary>
public enum ExpansionPreference
{
    /// <summary>All of them.</summary>
    Any,

    /// <summary>Those with children.</summary>
    Operation,

    /// <summary>Those after which the shortest formula can follow.</summary>
    Shortest
}
