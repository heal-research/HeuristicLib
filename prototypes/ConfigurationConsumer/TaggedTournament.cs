using HEAL.HeuristicLib.Execution;
using HEAL.HeuristicLib.Operators;
using HEAL.HeuristicLib.Prototypes.Documents;

namespace HEAL.HeuristicLib.Prototypes.Consumer;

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
