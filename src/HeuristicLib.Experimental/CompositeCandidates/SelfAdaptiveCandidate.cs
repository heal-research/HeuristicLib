using HEAL.HeuristicLib.Decoding;

namespace HEAL.HeuristicLib.CompositeCandidates;

/// <summary>
/// A problem's candidate, the object parameters, together with the strategy parameters a self-adaptive algorithm varies
/// with it, such as mutation step sizes.
/// </summary>
/// <remarks>
/// Operators vary the strategy parameters together with the object parameters, but no problem evaluates them (Schwefel,
/// 1981; Beyer and Schwefel, 2002). A self-adaptive candidate decodes to its object parameters, so an algorithm searches
/// it through a <see cref="DecodingAlgorithm{TCandidate, TSearchSpace, TProblem, TGenotype, TGenotypeSearchSpace, TSearchState}"/>.
/// Self-adaptation differs from an adaptation, which applies one runtime value to an operator's configured value for the
/// whole run.
/// </remarks>
public sealed record SelfAdaptiveCandidate<TObject, TStrategy>(TObject ObjectParameters, TStrategy StrategyParameters);
