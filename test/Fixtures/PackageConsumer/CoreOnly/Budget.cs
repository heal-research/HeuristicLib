using HEAL.HeuristicLib.Execution;

namespace PackageConsumer;

/// <summary>Omitting a parameter for Limit would trigger HLib0004 if the core package installed the analyzers.</summary>
public sealed record Budget(int Limit) : IConfigurationNode;
