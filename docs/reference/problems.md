# Problems and test functions

The problems of the core package, the candidate each one evaluates and the test functions it can optimize. [Problems](/guide/fundamentals/problems) explains how to use one and how to define your own.

<PageLookup label="Find a problem or a test function" example="Try Permutation or Rastrigin" />

## Problems

| Problem                                 | Candidate        | Objective                                                                                                                                        | Source                       |
| --------------------------------------- | ---------------- | ------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------- |
| `FuncProblem<TCandidate, TSearchSpace>` | Any              | Optimize the values of a function you supply, for one candidate or a [whole batch](/guide/interop/external-evaluation#score-a-batch-in-one-call) |                              |
| `TestFunctionProblem`                   | `RealVector`     | Optimize a [test function](#test-functions)                                                                                                      |                              |
| `MultiObjectiveTestFunctionProblem`     | `RealVector`     | Optimize a [test function with several objectives](#test-functions-with-several-objectives)                                                      |                              |
| `Zdt5`                                  | `BoolVector`     | Minimize two values computed from the number of ones in groups of bits                                                                           | Zitzler et al. (2000)        |
| `TravelingSalesmanProblem`              | `Permutation`    | Minimize the length of a round trip                                                                                                              |                              |
| `KnapsackProblem`                       | `BoolVector`     | Maximize the value of the packed items within a weight limit                                                                                     | Kellerer et al. (2004)       |
| `QuadraticAssignmentProblem`            | `Permutation`    | Minimize flow times distance when placing facilities at locations                                                                                | Koopmans and Beckmann (1957) |
| `SymbolicRegressionProblem`             | `ExpressionTree` | Fit a formula to data, see [symbolic regression](/guide/domains/symbolic-regression)                                                             |                              |
| `DecodedProblem`                        | Any              | Evaluate the candidates that a [decoder](/reference/glossary#decoder) maps genotypes to                                                          |                              |

`Zdt5` takes its number of bits, which is 30 plus a positive multiple of 5. The original publication uses 80.

`KnapsackProblem` scores a selection that is too heavy with its negative excess weight. With values that are not negative, a negative score therefore means that the selection does not fit.

`FuncProblem` is in `HEAL.HeuristicLib` and `DecodedProblem` in `HEAL.HeuristicLib.Decoding`. The other problems are in the namespace of their problem domain: `HEAL.HeuristicLib.TestFunctions` for the test functions and their problems, `HEAL.HeuristicLib.TravelingSalesman`, `HEAL.HeuristicLib.QuadraticAssignment`, `HEAL.HeuristicLib.Knapsack` and `HEAL.HeuristicLib.SymbolicRegression`.

## Test functions

Every function takes its number of dimensions, has a minimum of zero and provides a gradient.

| Function             | Domain per variable | Optimum   | Source                                     |
| -------------------- | ------------------- | --------- | ------------------------------------------ |
| `SphereFunction`     | -5.12 to 5.12       | All zeros | De Jong (1975)                             |
| `RastriginFunction`  | -5.12 to 5.12       | All zeros | Rastrigin (1974); Mühlenbein et al. (1991) |
| `RosenbrockFunction` | -2.048 to 2.048     | All ones  | Rosenbrock (1960); De Jong (1975)          |
| `AckleyFunction`     | -32.768 to 32.768   | All zeros | Ackley (1987); Bäck et al. (1993)          |
| `GriewankFunction`   | -600 to 600         | All zeros | Griewank (1981)                            |

## Test functions with several objectives

The ZDT functions take their number of dimensions, at least two, and minimize two objectives. `AsProblem()` turns one into a `MultiObjectiveTestFunctionProblem`. The optimum of every variable except the first is zero.

| Function | Domain per variable                          | Pareto front                              | Source                |
| -------- | -------------------------------------------- | ----------------------------------------- | --------------------- |
| `Zdt1`   | 0 to 1                                       | Convex                                    | Zitzler et al. (2000) |
| `Zdt2`   | 0 to 1                                       | Nonconvex                                 | Zitzler et al. (2000) |
| `Zdt3`   | 0 to 1                                       | Disconnected                              | Zitzler et al. (2000) |
| `Zdt4`   | 0 to 1 for the first, -5 to 5 for the others | Convex, behind many local fronts          | Zitzler et al. (2000) |
| `Zdt6`   | 0 to 1                                       | Nonconvex, with unevenly spread solutions | Zitzler et al. (2000) |

The original publication uses 30 dimensions for `Zdt1` to `Zdt3` and 10 for `Zdt4` and `Zdt6`.

## Functions that wrap or combine functions

An optimum at zero can favor operators that pull candidates toward the center. Wrap a function to move or distort it. The gradient variants take functions with a gradient and provide one themselves.

| Function                       | Does                                                                                           |
| ------------------------------ | ---------------------------------------------------------------------------------------------- |
| `ShiftedTestFunction`          | Adds a vector to the candidate before the evaluation, which moves the optimum the opposite way |
| `ShiftedGradientTestFunction`  | `ShiftedTestFunction` with a gradient                                                          |
| `RotatedTestFunction`          | Multiplies the candidate by a matrix, which can make variables depend on each other            |
| `RotatedGradientTestFunction`  | `RotatedTestFunction` with a gradient                                                          |
| `ScaledTestFunction`           | Multiplies each variable by a factor before the evaluation and the result by another one       |
| `ScaledGradientTestFunction`   | `ScaledTestFunction` with a gradient                                                           |
| `CombinedTestFunction`         | Turns several functions of the same dimension into the objectives of one function              |
| `CombinedGradientTestFunction` | `CombinedTestFunction` with a gradient for each objective                                      |

Shifting `RosenbrockFunction` by `0.5` in every variable moves its optimum from all ones to `0.5`. A shifted, rotated or scaled function keeps the bounds of its inner function, so check that the optimum is still inside them. A combined function uses the range that all of its functions share.

## References

- Ackley, D. H. (1987). [A connectionist machine for genetic hillclimbing](https://doi.org/10.1007/978-1-4613-1997-9). Kluwer Academic Publishers.
- Bäck, T., Rudolph, G. and Schwefel, H.-P. (1993). Evolutionary programming and evolution strategies: Similarities and differences. Proceedings of the Second Annual Conference on Evolutionary Programming, 11–22.
- De Jong, K. A. (1975). An analysis of the behavior of a class of genetic adaptive systems. PhD thesis, University of Michigan.
- Griewank, A. O. (1981). [Generalized descent for global optimization](https://doi.org/10.1007/BF00933356). Journal of Optimization Theory and Applications 34(1), 11–39.
- Kellerer, H., Pferschy, U. and Pisinger, D. (2004). [Knapsack problems](https://doi.org/10.1007/978-3-540-24777-7). Springer.
- Koopmans, T. C. and Beckmann, M. (1957). [Assignment problems and the location of economic activities](https://doi.org/10.2307/1907742). Econometrica 25(1), 53–76.
- Mühlenbein, H., Schomisch, M. and Born, J. (1991). [The parallel genetic algorithm as function optimizer](<https://doi.org/10.1016/S0167-8191(05)80052-3>). Parallel Computing 17(6–7), 619–632.
- Rastrigin, L. A. (1974). Sistemy ekstremal'nogo upravleniya [Systems of extremal control]. Nauka.
- Rosenbrock, H. H. (1960). [An automatic method for finding the greatest or least value of a function](https://doi.org/10.1093/comjnl/3.3.175). The Computer Journal 3(3), 175–184.
- Zitzler, E., Deb, K. and Thiele, L. (2000). [Comparison of multiobjective evolutionary algorithms: Empirical results](https://doi.org/10.1162/106365600568202). Evolutionary Computation 8(2), 173–195.
