# Symbolic regression and genetic programming

**Working specification for [#10](https://github.com/heal-research/HeuristicLib/issues/10) and [#24](https://github.com/heal-research/HeuristicLib/issues/24).** One integration PR. The design is agreed at the level of behavior and ownership. C# fragments describe intended caller experience. They are neither declarations of an implemented API nor compilable examples against the base revision.

Start with the [implementation checklist](implementation.md) and [acceptance scenarios](acceptance.md). Download [the offline reader](reader.html) and open it locally for searchable chapters, historical decisions and interactive diagrams.

The Markdown chapters are the source of truth. The reader is a snapshot with 157 diagrams and excerpts from 138 earlier decisions. Some examples show alternatives that were later superseded. The complete investigation, including prototypes and raw measurements, remains in the private archive.

## The ordinary path

A domain user supplies observations and optional restrictions. A fitted predictor owns everything needed to predict on new inputs.

```csharp
var estimator = new SymbolicRegressionEstimator(maximumLength: 50);
var model = estimator.Fit(trainingData, random);
var predictions = model.Predict(testInputs);
```

An optimization user can take the same specification to an explicit algorithm. The problem binds the training inputs and the target. The algorithm works with immutable candidates. Model creation retains the prediction transform used for scoring.

```csharp
var problem = estimator.CreateProblem(trainingData);
var state = await algorithm.RunToCompletionAsync(problem, random);
var winner = SelectWinner(state, problem);
var model = problem.CreateModel(winner.Candidate);
```

`SelectWinner` stands for caller selection, including any final feasibility checks. Use independent random streams for independent runs. Construct `SymbolicRegressionProblem` directly when working with an explicit space. A simulation may use just the compiled mathematical expression.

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

## How to use this branch

This directory is temporary review material outside the published guide. Update these chapters when implementation evidence changes a decision. Transfer durable contracts, examples, diagrams and regression tests to their maintained homes. Before squash merge remove this directory and check the final diff. Squashing alone keeps files still present at the tip. Retain the private investigation archive separately.
