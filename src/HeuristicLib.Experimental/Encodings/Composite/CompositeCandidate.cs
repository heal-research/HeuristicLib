namespace HEAL.HeuristicLib.Encodings.Composite;

/// <summary>A candidate of two components, identified by their position.</summary>
/// <remarks>Give the components names with a record of your own and a component per property instead.</remarks>
public record CompositeCandidate<T1, T2>(T1 Part1, T2 Part2);

/// <summary>A candidate of three components, identified by their position.</summary>
/// <inheritdoc cref="CompositeCandidate{T1, T2}" path="/remarks"/>
public record CompositeCandidate<T1, T2, T3>(T1 Part1, T2 Part2, T3 Part3);
