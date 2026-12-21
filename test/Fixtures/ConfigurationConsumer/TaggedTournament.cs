using HEAL.HeuristicLib.Configuration.Declarations;
using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;

namespace HEAL.HeuristicLib.Tests.Consumer;

/// <summary>A consumer adds a label to a library selector. The inherited setting reaches the base constructor.</summary>
[Configuration("Consumer.TaggedTournament")]
public sealed partial record TaggedTournament<TCandidate> : TournamentSelector<TCandidate>
{
    public TaggedTournament(int tournamentSize)
        : base(tournamentSize)
    {
    }

    [Parameter]
    public required string Label { get; init; }
}
