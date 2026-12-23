namespace HEAL.HeuristicLib.Server;

/// <summary>Tells the programs of this server apart from those of another one on the same platform.</summary>
public sealed class ServerIdentity
{
    /// <summary>The name from the database. All replicas of a server share it.</summary>
    public string Name { get; set; } = "";
}
