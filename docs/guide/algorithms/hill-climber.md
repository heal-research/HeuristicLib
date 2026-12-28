# Hill climber

Start from one candidate and ask whether a small change improves it. For a route, the change could be [reversing a segment](../operator-playground). A successful move becomes the starting point for the next step.

## When should the search move?

<script setup>
import NeighborBatches from "../../.vitepress/theme/figures/NeighborBatches.vue";
</script>

<NeighborBatches>

The current score is 10 and smaller is better. Change the batch size to see which neighbors the search pays to evaluate. The eight illustrative scores stay fixed.

</NeighborBatches>

With `BatchSize = 1`, first improvement takes 9 after three evaluations. With two neighbors per batch it sees 9 and 7 together and takes 7. Best improvement spends eight evaluations to reach 3.

## Why do both directions sometimes agree?

The [default](/reference/algorithms#hillclimberdefaults) batch holds 100 neighbors. Even `FirstImprovement` waits for that entire batch. Try a smaller `BatchSize` when scoring is expensive and improvements are common. Larger batches can help if evaluation runs efficiently in parallel.

## Interpret the stopping point

The `Neighborhood` decides which neighbors a step goes through. The run ends when none of them improves the incumbent. `HillClimber.For(problem)` uses a mutator and draws 100 random neighbors per step. Such a sample can miss an improving move. Try more neighbors, a different mutator or several starting seeds before concluding the route cannot improve, or go through every neighbor as shown next.

## Search with moves

Name the neighborhood whose [moves](../fundamentals/operators#moves) the climber should examine:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/MoveDocumentationSpecs.cs#move-hill-climber{csharp}

This climber stops only when no reversal of a segment shortens the route. The problem scores a reversal from the connections that change, which is much faster on long routes. The climber evaluates the whole route only for a neighbor it wants to move to, so every published score comes from a full evaluation. In the last step it does so for the best neighbor it saw. If that evaluation contradicts the score, the run fails and names the problem and the move.

If the problem cannot score a kind of move, the climber evaluates every neighbor in full. [Add the scores to the evaluator](/extend/writing-moves#add-scores-to-a-problem-you-cannot-change) when you cannot change the problem. From then on, a move without scores ends the run with an error that names the move.

A real vector has no list of neighbors, so its mutators always need a number. A route of 1,000 stops has 499,500 reversals, so draw some of them at random when going through all of them takes too long:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/MoveDocumentationSpecs.cs#sampled-moves{csharp}

Each step now examines at most 500 reversals, and only as many as it needs to find an improvement. The initializer syntax says the same with `Neighborhood = new InversionMutator().Sampled(500)`.

By default the search reads a neighborhood in a fixed order and therefore prefers the moves at the front. `new InversionNeighborhood().Shuffled()` draws a new order for each step.

A scored neighbor counts as one evaluation, like any other neighbor. To learn how many were scored, [count](../execution/observability-and-analysis#count-time-and-observe-an-operator) with `OperatorCountMetric.ScoredNeighbors`.

## Start from a solution

Pass a search state to continue from it, for example from the result of another algorithm. The climber publishes only what it finds, not the start. If the start is already a local optimum, it publishes no state at all (unless a `Reevaluation` is due), and `RunToCompletion` throws because there is no last state. When that can happen, stream the run and keep the start:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/MoveDocumentationSpecs.cs#climb-from-start{csharp}

The start keeps the quality it was given. If another evaluator gave it, such as one without your penalty, the search compares and scores its neighbors from the wrong quality.

## Compare the result

Read the final `SingleSolutionState` and compare against a [genetic algorithm](./genetic-algorithm) with the [same evaluation budget](/examples/compare-algorithms).
