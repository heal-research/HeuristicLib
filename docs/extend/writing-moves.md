# Writing moves

Write a move when a search should examine small changes one by one or score them faster than a full evaluation. If a random change is all you need, [write a mutator](/extend/writing-operators) instead.

The example assigns jobs to two machines so that both finish at nearly the same time. Its move exchanges a job of the first machine with a job of the second.

| Part                              | Write it when                                           |
| --------------------------------- | ------------------------------------------------------- |
| Move                              | Always                                                  |
| Neighborhood that lists all moves | A local search should examine every change of this kind |
| Mutator that draws a move         | A search should apply random changes of this kind       |
| Scores                            | A change can be scored without evaluating the neighbor  |

## Describe the change

A move holds what changes and knows how to apply it. Use a `readonly record struct`, because a search creates many moves and compares them by value:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#move-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#move-type{csharp}

`Apply` returns a new candidate and leaves its argument unchanged. It draws nothing at random, so a search can score a move first and apply it later.

## List the moves

`ListMoves` returns every move as a lazy sequence, so a search that finds an improvement early never asks for the rest:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#move-neighborhood{csharp}

If the list depends on the problem or its search space, name their types as well. `MoveNeighborhood<TCandidate, TSearchSpace, TMove>` receives the search space, and `MoveNeighborhood<TCandidate, TSearchSpace, TProblem, TMove>` receives both:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#problem-neighborhood{csharp}

`MoveMutator` has the same three forms. A run with another problem refuses such a neighborhood before it starts.

## Draw a move

`TryDrawMove` draws one move. It returns `false` when the candidate has none, such as here when all jobs are on one machine:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#move-mutator{csharp}

## Score a move

The problem scores a move. It receives the current candidate with its objective vector and returns the objective vector of each neighbor. Return the complete vector, not the difference. This one computes the difference between the machines once and derives every score from it:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#move-problem{csharp}

Score moves only when a candidate always has the same objective vector. A noisy evaluation has no scores.

Scores belong to one type of move. The problem above scores `ExchangeMove` and nothing else. A move of your own that inserts a stop elsewhere is not scored by a problem that scores the library's `TranslocationMove`, even if both lead to the same route. Use the move type the problem knows, or implement `IScoresMoves` for yours too.

`ScoreMoves` may be called from several threads at once, when several runs share the problem or a neighborhood [scores in parallel](#change-how-a-batch-is-scored). Compute what you need in the method, as above, and synchronize counters or caches that you keep in the problem.

A scored neighbor is not evaluated. If your problem counts its evaluations, for example to change its data after every 100 of them, scored neighbors do not advance the count, and a search with scores sees far fewer changes. Count the moves in `ScoreMoves` if they should.

The current objective vector is always finite here. While the current solution has an infinite cost, such as a forbidden connection, the search evaluates its neighbors in full.

A subclass of a problem does not use the inherited scores, because it may evaluate candidates differently. If the scores fit, or if the subclass has its own, override `FindMoveScores<TMove>()` and return `this as IScoresMoves<TCandidate, TMove>`.

## Add scores to a problem you cannot change

Scores can also live in a class of their own. `TwoMachineProblem` does not know `BitFlipMove`, the library's move that would hand one job to the other machine. This class scores it:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#separate-scores{csharp}

Add it to the evaluator of the search:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#separate-scores-usage{csharp}

Call `WithMoveScores` once for each kind of move. The scores added last come first, then the earlier ones, then those of the problem. Limits, caches and evaluators that change qualities treat added scores like scores of the problem, whichever comes first in the chain.

Adding scores also states that the search should be fast. A move that has no scores, neither added nor from the problem, now ends the run with an error that names it. Without added scores, such a move is evaluated in full. Neighbors without a move, such as those of a mutator that only returns finished candidates, are always evaluated in full.

The scores hold data of one problem, so the evaluator fits only runs over that problem. It cannot be saved in a [configuration document](/guide/configuration/catalogs).

## Use the parts

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#move-usage{csharp}

The climber examines every exchange and uses the scores of the problem. `ExchangeMutator` applies one random exchange in any algorithm that takes a mutator, and `new ExchangeMutator().Sampled(50)` gives the climber 50 random exchanges per step.

## Change how a batch is scored

Most neighborhoods never need this section. The bases above create their batches, and `Neighbors.FromMoves` and `Neighbors.FromBuilt` do so in an executor of your own. Derive from `Neighbors<TCandidate>` only to change what another batch does. This one scores its two halves at the same time:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#derived-neighbors{csharp}

- `Count`, `Build` and `Select` have no default. `Select` wraps the selection of the inner batch, so that only the selected neighbors are scored. `Shuffled()` and mixed batches select many small parts of one large batch.
- `GetMove` and `ScoreWith` have defaults that know nothing: a finished neighbor without a move, and no scores. Pass both on when you wrap a batch.

To use it, write a [wrapper](/extend/writing-wrappers) around `IOperator<Exploration, TCandidate>` whose executor returns `child.Explore(current, batchSize, random).Select(neighbors => new HalvedNeighbors<TCandidate>(neighbors))`.

## Test the score

A wrong score misleads the search. A run notices it only for the neighbors it evaluates in full: those it moves to and the best one of the last step. Compare the scores with full evaluations for every move of a small candidate:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/MoveAuthoringDocumentationSpecs.cs#move-score-test{csharp}

With real-valued objectives, compare with a small tolerance. `evaluator.VerifyingScores()` makes the same comparison for every neighbor of a whole run. Include the cases where the change touches the ends of the candidate or neighboring positions.

## Next steps

- [Search with moves](/guide/algorithms/hill-climber#search-with-moves) shows how a hill climber uses them.
- [Operators by representation](/reference/operators) lists the built-in moves.
- [Write an algorithm](/extend/writing-algorithms) that draws or explores neighbors itself.
