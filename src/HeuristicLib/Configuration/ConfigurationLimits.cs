namespace HEAL.HeuristicLib;

/// <summary>How much the library accepts or reports, so that a small document cannot keep a host busy.</summary>
internal static class ConfigurationLimits
{
    /// <summary>The most configurations that a chain of children and references can hold, counting the one it starts from.</summary>
    /// <remarks>Type inference, construction and export recurse once per level, so the limit keeps them within the stack.</remarks>
    internal const int Depth = 64;

    /// <summary>The most configurations that the root of a document can describe, counting a shared one at each of its places.</summary>
    /// <remarks>
    /// Sharing on every level doubles the places each time. A small document could otherwise describe more than a validation or
    /// a comparison, which visit each place, can finish.
    /// </remarks>
    internal const int Size = 10_000;

    /// <summary>The most parameter candidates that the grids of one document can give together.</summary>
    internal const int Candidates = 10_000;

    /// <summary>The most findings that a report lists.</summary>
    internal const int Findings = 1_000;
}
