using HEAL.HeuristicLib.Configuration;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib;

/// <summary>Returns every state unchanged.</summary>
[Configuration("IdentityInterceptor")]
public sealed record IdentityInterceptor<TCandidate, TSearchState> : StatelessInterceptor<TCandidate, TSearchState>
    where TSearchState : class, ISearchState
{
    public override TSearchState Transform(TSearchState currentState, TSearchState? previousState, IRandomNumberGenerator random) => IdentityInterceptor.Transform(currentState, previousState);
}

public static class IdentityInterceptor
{

    public static TSearchState Transform<TSearchState>(TSearchState currentState, TSearchState? previousState)
        where TSearchState : class, ISearchState => currentState;
}
