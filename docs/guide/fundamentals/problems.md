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

## What belongs in a problem

Keep behavior that defines the optimization question in the problem:

- candidate evaluation
- domain data needed by evaluation
- the search space
- minimize or maximize directions

Keep search policy in the algorithm configuration. Population size, mutation strength and stopping criteria describe how to search, not what counts as a good answer.

## Built-in problems

Use a built-in problem to learn the library, test an operator or compare algorithms.

| Problem                             | Candidate        | Objective                                                                            | Source                       |
| ----------------------------------- | ---------------- | ------------------------------------------------------------------------------------ | ---------------------------- |
| `TestFunctionProblem`               | `RealVector`     | Minimize a [test function](#test-functions)                                          |                              |
| `MultiObjectiveTestFunctionProblem` | `RealVector`     | Score several values at once, such as the two of `Zdt1` to `Zdt4` and `Zdt6`         | Zitzler et al. (2000)        |
| `Zdt5`                              | `BoolVector`     | Minimize two values computed from bits                                               | Zitzler et al. (2000)        |
| `TravelingSalesmanProblem`          | `Permutation`    | Minimize the length of a round trip                                                  |                              |
| `QuadraticAssignmentProblem`        | `Permutation`    | Minimize flow times distance when placing facilities at locations                    | Koopmans and Beckmann (1957) |
| `SymbolicRegressionProblem`         | `ExpressionTree` | Fit a formula to data, see [symbolic regression](/guide/domains/symbolic-regression) |                              |

The problems in this example are in `HEAL.HeuristicLib.Problems.TestFunctions`, `HEAL.HeuristicLib.Problems.TravelingSalesman` and `HEAL.HeuristicLib.Problems.QuadraticAssignment`, and `RealMatrix` is in `HEAL.HeuristicLib.Numerics`. `flowValues` and `distanceValues` are `double[,]` matrices:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ProblemDocumentationSpecs.cs#built-in-problems{csharp}

`Zdt5` takes its number of bits, which is 30 plus a positive multiple of 5. The original publication uses 80.

`TsplibTspInstanceProvider.LoadData` reads a traveling salesperson instance from a TSPLIB file. The [traveling salesperson example](/examples/traveling-salesperson) shows how.

### Test functions

All of these take the number of dimensions and have a minimum of zero.

| Function             | Domain per variable | Optimum   | Source                                     |
| -------------------- | ------------------- | --------- | ------------------------------------------ |
| `SphereFunction`     | -5.12 to 5.12       | All zeros | De Jong (1975)                             |
| `RastriginFunction`  | -5.12 to 5.12       | All zeros | Rastrigin (1974); Mühlenbein et al. (1991) |
| `RosenbrockFunction` | -2.048 to 2.048     | All ones  | Rosenbrock (1960); De Jong (1975)          |
| `AckleyFunction`     | -32.768 to 32.768   | All zeros | Ackley (1987); Bäck et al. (1993)          |
| `GriewankFunction`   | -600 to 600         | All zeros | Griewank (1981)                            |

An optimum at zero can favor operators that pull candidates toward the center. Wrap a function to move or distort it:

- `ShiftedTestFunction` adds a vector to the candidate before the evaluation. The optimum moves the opposite way. Shifting `RosenbrockFunction` by `0.5` in every variable moves it from all ones to `0.5`.
- `RotatedTestFunction` multiplies the candidate by a matrix first. A rotation can make variables depend on each other that the inner function treats separately.
- `ScaledTestFunction` multiplies each variable by a factor first and the result by another one.

The bounds stay those of the inner function, so check that the optimum is still inside them. `CombinedTestFunction` turns several functions of the same dimension into the objectives of one problem.

### Creators and the search space

Built-in problems expose their search space, and a run hands it to every operator. A creator therefore needs no search space argument. Passing one pins its bounds instead of taking them from the run:

<<< ../../../test/HeuristicLib.Tests.Docs/Fundamentals/ProblemDocumentationSpecs.cs#problem-creator{csharp}

## Single and multiple objectives

Use `SingleObjective.Minimize` or `SingleObjective.Maximize` for one value. Multiobjective problems return several values and provide one direction for each. A multiobjective algorithm such as NSGA-II then works with dominance instead of reducing every tradeoff to one score.

`FuncProblem.Create` takes a function that returns one number. For several values, call the constructor `new FuncProblem<TCandidate, TSearchSpace>(...)`, as the [container example](/examples/multi-objective#define-the-problem) does.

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

When evaluation dominates the run time, set `MaxDegreeOfParallelism` on a problem derived from `SingleSolutionProblem` to evaluate the candidates of a batch in parallel. [Run batches in parallel](/guide/execution/running-algorithms#run-batches-in-parallel) explains when that pays off.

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

- Ackley, D. H. (1987). [A connectionist machine for genetic hillclimbing](https://doi.org/10.1007/978-1-4613-1997-9). Kluwer Academic Publishers.
- Bäck, T., Rudolph, G. and Schwefel, H.-P. (1993). Evolutionary programming and evolution strategies: Similarities and differences. Proceedings of the Second Annual Conference on Evolutionary Programming, 11–22.
- De Jong, K. A. (1975). An analysis of the behavior of a class of genetic adaptive systems. PhD thesis, University of Michigan.
- Griewank, A. O. (1981). [Generalized descent for global optimization](https://doi.org/10.1007/BF00933356). Journal of Optimization Theory and Applications 34(1), 11–39.
- Koopmans, T. C. and Beckmann, M. (1957). [Assignment problems and the location of economic activities](https://doi.org/10.2307/1907742). Econometrica 25(1), 53–76.
- Mühlenbein, H., Schomisch, M. and Born, J. (1991). [The parallel genetic algorithm as function optimizer](<https://doi.org/10.1016/S0167-8191(05)80052-3>). Parallel Computing 17(6–7), 619–632.
- Rastrigin, L. A. (1974). Sistemy ekstremal'nogo upravleniya [Systems of extremal control]. Nauka.
- Rosenbrock, H. H. (1960). [An automatic method for finding the greatest or least value of a function](https://doi.org/10.1093/comjnl/3.3.175). The Computer Journal 3(3), 175–184.
- Zitzler, E., Deb, K. and Thiele, L. (2000). [Comparison of multiobjective evolutionary algorithms: Empirical results](https://doi.org/10.1162/106365600568202). Evolutionary Computation 8(2), 173–195.
