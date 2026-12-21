using HEAL.HeuristicLib.Execution;

namespace PackageConsumer;

/// <summary>A configuration whose author forgot to declare its stored setting <see cref="Limit"/>.</summary>
public sealed record Budget(int Limit) : IConfigurationNode;
