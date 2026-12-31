# Symbolic regression and genetic programming

Fit a symbolic formula from training data and use it to predict new observations. Start with ordinary scalar regression. Add a grammar, a fixed formula structure, vector inputs or physical dimensions using the same expression trees and genetic operators. Check how the fitted predictor behaves over the domain you care about.

[Implementation plan](implementation.md) · [Acceptance scenarios](acceptance.md) · [Performance baseline](performance.md) · [Offline reader](reader.html)

## The ordinary path

```csharp
var estimator = new SymbolicRegressionEstimator();
var model = estimator.Fit(trainingData, random);
var predictions = model.Predict(testInputs);
```

By default, use all input columns, infer the vocabulary and result requirements from the data, minimize mean squared error and fit a linear output scale. The model keeps its coefficients and calibration. Prediction needs only the columns the formula reads.

## When you choose the algorithm

```csharp
var problem = estimator.CreateProblem(trainingData);
var state = await algorithm.RunToCompletionAsync(problem, random);
var winner = SelectWinner(state, problem);
var model = problem.CreateModel(winner.Candidate);
```

Both routes bind the same problem. The explicit algorithm controls its own budget, operators and refinement schedule. `SelectWinner` stands for applying the problem's ordering and any required final checks. Construct `SymbolicRegressionProblem` directly when supplying a search space.

## How the parts fit

1. **Declare.** A symbol describes a calculation or terminal. A draft combines declarations into a formula. An immutable tree holds one candidate and its current parameter values.
2. **Search.** The space defines legal trees. Creators and variation operators ask it what can fit at a particular position. A template fixes part of the formula and lets the same operators search for the remaining expressions.
3. **Evaluate.** Compile the tree for batched execution. A regression problem scores predictions. A refiner can return a new candidate with better parameters. Other applications can use the compiled expression directly.
4. **Select and predict.** Choose a candidate, freeze the training calibration and check the resulting predictor. The [worked example](acceptance.md#s2-constrained-composition) shows why even a perfect training score can violate a requested behavior.

## Read by responsibility

| Question                                       | Contract                                                     |
| ---------------------------------------------- | ------------------------------------------------------------ |
| What does a candidate mean?                    | [Expressions, symbols and binding](expressions.md)           |
| What runs for each observation?                | [Data, typing and execution](execution.md)                   |
| What can an operator change?                   | [Search spaces, grammars and variation](search.md)           |
| What stays fixed across individuals?           | [Templates and multiple results](templates.md)               |
| How are coefficients fitted and models scored? | [Regression, fitting and prediction](regression.md)          |
| What can be rejected, penalized or proven?     | [Dimensions and behavioral constraints](constraints.md)      |
| How can users reuse and extend the system?     | [Transfer, simplification and applications](applications.md) |

## Invariants

1. Preserve [#13](https://github.com/heal-research/HeuristicLib/issues/13). One persistent tree for editing, compact postorder instructions for evaluation. Execution plans and search guidance stay out of candidate identity.
2. One search space and the same operators serve ordinary and restricted expressions. With no restrictions, select directly. Do not materialize allowed sets or charge ordinary nodes for unused features.
3. A space decides membership. An evaluator scores. A refiner returns a replacement. A fitted model predicts. Numerical evidence of a good score cannot overrule a hard requirement.
4. Bind data and configuration at the relevant boundary. Snapshot collection arguments into value-equal immutable storage such as `ValueArray` and `ValueMap`. Keep mutable buffers, random streams and cancellation in individual calls or runs.
5. The common path must stay small. A specialist feature needs a concrete caller or a test. Keep optional behavior out of the default execution cost.

## Scope and status

Working specification for [#10](https://github.com/heal-research/HeuristicLib/issues/10) and [#24](https://github.com/heal-research/HeuristicLib/issues/24). Deliver one integration PR in eight milestones. The C# sketches illustrate intended usage. The [baseline workload](performance.md#replay-the-baseline) uses the API of the base revision.

The [scope limits](applications.md#deliberate-limits) exclude generalized variable projection and the solver-to-algorithm adapter. Resolve the [two remaining estimator examples](regression.md#estimator-integration) during milestone 8, once their underlying APIs exist.

These Markdown chapters take precedence over the reader’s 157 historical diagrams and 138 decision excerpts. Keep this directory on the working branch. Before squash merge, transfer durable examples, diagrams, decisions and tests to their maintained homes, remove the directory and verify the final diff. Keep the investigation archive separately.
