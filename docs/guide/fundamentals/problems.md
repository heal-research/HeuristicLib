# Problems

A problem is the boundary between your domain and the search algorithm. It tells HeuristicLib which candidates are valid, how to evaluate them and how to compare their objective values.

## Start with a function problem

When evaluation is a single function, `FuncProblem.Create` is the shortest useful definition:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ProblemDocumentationSpecs.cs#problem-function-imports{csharp}

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ProblemDocumentationSpecs.cs#problem-function{csharp}

The candidate `[0, 0, 0]` has value `0` and is the global optimum of this sphere function (De Jong, 1975).

<script setup>
import SphereCandidate from "../../.vitepress/theme/figures/SphereCandidate.vue";
</script>

<SphereCandidate>

Explore integer points in this continuous search space. Each slider changes one coordinate. The problem sums their squares and returns a one-element objective vector. The objective favors the smaller sum.

</SphereCandidate>

The function can take more than the candidate:

| Parameters                                                                                   | Use                                                            |
| -------------------------------------------------------------------------------------------- | -------------------------------------------------------------- |
| `(RealVector candidate)`                                                                     | The value depends on the candidate only                        |
| `(RealVector candidate, IRandomNumberGenerator random)`                                      | The evaluation draws random numbers, such as a noisy objective |
| `(RealVector candidate, IRandomNumberGenerator random, CancellationToken cancellationToken)` | The evaluation takes long and should stop when the run does    |

A function that takes an `IReadOnlyList<RealVector>` instead [scores a whole batch in one call](/guide/interop/external-evaluation#score-a-batch-in-one-call).

## What belongs in a problem

Keep behavior that defines the optimization question in the problem:

- candidate evaluation
- domain data needed by evaluation
- the search space
- minimize or maximize directions

Keep search policy in the algorithm configuration. Population size, mutation strength and stopping criteria describe how to search, not what counts as a good answer.

## Built-in problems

Use a built-in problem to learn the library, test an operator or compare algorithms. The [problem catalog](/reference/problems) lists them all, with their candidate types, test functions and sources.

The problems in this example are in `HEAL.HeuristicLib.TestFunctions`, `HEAL.HeuristicLib.TravelingSalesman`, `HEAL.HeuristicLib.QuadraticAssignment` and `HEAL.HeuristicLib.Knapsack`, and `RealMatrix` is in `HEAL.HeuristicLib.Numerics`. `flowValues` and `distanceValues` are `double[,]` matrices:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ProblemDocumentationSpecs.cs#built-in-problems{csharp}

In a knapsack, a selection that is too heavy scores its negative excess weight. The score rises as the excess shrinks, which guides a search toward selections that fit. Use whole numbers as weights when a selection may fill the capacity exactly, because sums of fractions are rounded.

`TsplibTspInstanceProvider.LoadData` reads a traveling salesperson instance from a TSPLIB file. The [traveling salesperson example](/examples/traveling-salesperson) shows how.

### Creators and the search space

Built-in problems expose their search space, and a run hands it to every operator. A creator therefore needs no search space argument. Passing one pins its bounds instead of taking them from the run:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ProblemDocumentationSpecs.cs#problem-creator{csharp}

## Single and multiple objectives

Use `SingleObjective.Minimize` or `SingleObjective.Maximize` for one value. Multiobjective problems return several values and provide one direction for each. A multiobjective algorithm such as NSGA-II then works with dominance instead of reducing every tradeoff to one score.

The function you pass to `FuncProblem.Create` may return one number or one value for each objective. The [container example](/examples/multi-objective#define-the-problem) returns an array of two.

See [Objective vectors and evaluated candidates](/guide/fundamentals/objectives) for comparison semantics.

## When to create a problem type

Create a dedicated problem type when evaluation needs named domain data, validation or reusable behavior. A domain type makes that contract visible and avoids closing over a large mutable object graph in a delegate.

Derive from `SingleSolutionProblem` and override `Evaluate` to score one candidate. The base class evaluates whole batches for you. This problem from the [production planning example](/examples/custom-problem) keeps its data in a `ProductionPlan`:

<<< ../../../test/HeuristicLib.Tests.Docs/Examples/CustomProblem/ProductMixProblem.cs#custom-problem-problem{csharp}

The three type arguments are the problem itself, its candidate and its search space. Repeating the problem's own name is easy to forget. The compiler then reports CS0305, wrong number of type arguments.

The [full example](/examples/custom-problem) explains the choice of representation and how to treat candidates that violate a constraint.

Evaluation should be safe to call more than once. Parallel algorithms and experiments may evaluate different candidates concurrently. If evaluation uses randomness, derive it from the run's explicit random source rather than hidden global state.

## Slow evaluations

The batch checks for [cancellation](/guide/execution/running-algorithms#cancel) between candidates and passes the run's token to each `Evaluate` call. A long evaluation, such as a simulation, can use that token to stop during the call.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RunningAlgorithmsDocumentationSpecs.cs#slow-problem{csharp}

Pass the token on or call `ThrowIfCancellationRequested()` regularly. A problem that evaluates on another problem should pass the token on as well.

When evaluation dominates the run time, set `MaxDegreeOfParallelism` on a problem derived from `SingleSolutionProblem`, or pass `maxDegreeOfParallelism` to `FuncProblem.Create`, to evaluate the candidates of a batch in parallel. [Run batches in parallel](/guide/execution/running-algorithms#run-batches-in-parallel) explains when that pays off.

When the evaluation waits for a service, or one function scores a whole batch, see [External evaluation](/guide/interop/external-evaluation).

## Checklist

Before choosing an algorithm, verify that:

- the candidate type can express every acceptable answer
- the search space states which candidates are valid, and every operator keeps candidates inside it
- evaluation always returns the expected number of objectives
- every objective has the correct minimize or maximize direction
- evaluation failures produce clear domain errors
- repeated evaluation is safe

## Next steps

- [Search spaces](/guide/fundamentals/search-spaces) continues the guide with the candidates a problem accepts.
- [Objectives and candidates](/guide/fundamentals/objectives) covers objective direction and evaluated candidates.

## References

- De Jong, K. A. (1975). An analysis of the behavior of a class of genetic adaptive systems. PhD thesis, University of Michigan.
