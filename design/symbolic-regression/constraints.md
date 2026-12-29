# Dimensions and behavioral constraints

[Overview](README.md) · [Structural legality](search.md) · [Fitted models](regression.md)

## Four questions with different answers

| Stage        | Question                                                     | Contract                                                   |
| ------------ | ------------------------------------------------------------ | ---------------------------------------------------------- |
| Construction | Could this partial tree still succeed?                       | Prune proven contradictions. Keep unresolved alternatives. |
| Admission    | Does the complete expression satisfy every hard requirement? | Check the actual combined tree, bindings and context.      |
| Scoring      | How much does a candidate violate a preference?              | Return numerical objectives with declared directions.      |
| Verification | What can we establish over a domain?                         | Return a report with coverage, evidence and uncertainty.   |

Reuse declarations where the mathematics agrees. Keep grammar matching, type inference, dimension solving and interval enclosures specialized. Operators query the space, placement and builder. Avoid a universal rule interface that treats unknown feasibility, a poor score and failed proof as equivalent.

## Physical dimensions

```csharp
var dimensions = new DimensionRule(
    inputs: [("duration", Time), ("distance", Length)],
    requiredResult: Length / Time);
var analysis = dimensions.Analyze(candidate);
```

`PhysicalDimension` combines the seven SI bases with exact rational exponents. The default is dimensionless. Use a fast integral path where possible. Products add exponents, quotients subtract them and sums require agreement. An exponent changing physical dimensions must be structural. A scalar and a vector can both represent lengths. Array shape and dimension make independent requirements.

Derive relationships for compositions. Opaque operations need an explicit dimension signature for dimension-aware use. Defaults for constants and parameters are dimensionless. Allow fixed declarations and opt-in `ParameterDimension.Infer`. Solve once per binding, propagate in both directions and retain known facts even if another relation conflicts. Check local equations before coupled solving. Distinguish valid, ambiguous and inconsistent assignments. Inspect occurrences through points and bindings in coordinate order.

For example, fitting `k * duration` to distance determines k as length per time. Two unknown factors in `k * c * duration` generally do not have unique individual dimensions. An unfinished branch can remain possible. Hard membership and final checked models require a unique resolution. For a soft preference, give the regression problem a violation metric derived from the same dimension rule. Supply its required dimension rule explicitly at finalization. A bound hard rule follows the problem automatically. Output scaling uses a dimensionless slope and target-dimensional intercept.

Count inconsistent subtrees symmetrically for commutative operands. Count an incompatible target once if the root is otherwise consistent. For a consistent system count independent unresolved parameter dimensions. Zero violation requires a unique solution.

## Shape means behavior here

`ArrayShape` describes the dimensions of a value. `ShapeRule` describes how a scalar model behaves. Distinguish bounds on output, first partial derivative and secant slope. Increasing and decreasing are non-strict. Monotonicity can hold without differentiability. The `Shape` factories create individual `ShapeRule` predicates. `ShapeConstraints` groups ordered rules, a region and a check method.

```csharp
var domain = InputRegion.ObservedBounds(trainingData.Inputs);
var falling = new ShapeConstraints(domain.Below("x", 0),
    [Shape.DecreasesWith("x"), Shape.AtLeast(100)]);
var rising = new ShapeConstraints(domain.Above("x", 20),
    [Shape.IncreasesWith("x")]);
```

These rules impose no relationship across the gap. A single rule group over `OnUnion` can require ordering across disconnected regions when other coordinates match. Preserve open endpoints. Distinguish an enclosing box from observed tuples. A row filter may leave inputs unspecified. Generation and verification need complete domains. Hold categorical inputs fixed and retain their labels in diagnostics.

### Scores during search

Default to observed rows. Offer explicit points and simple deterministic sweeps. Prepare the same inputs once per check. Compare adjacent distinct coordinates along a line with other inputs held fixed. Use explicit points for correlated or complicated domains. Insufficient coverage gives no passing score. Keep checks on the final model separate from checks on a learned body in formal coordinates.

In [S2](acceptance.md#s2-constrained-composition), check f in its own coordinates and the final predictor in the original inputs. The input frame has a vector column `spectrum` and a scalar column `temperature`. The grammar for f only permits its formal variable u. The frame `formalInputs` holds u = 0 and u = 1. Use observed rows for both checks within the specified bounds.

```csharp
var f = new EvolvableExpression("f", ["u"]);
var g = new EvolvableExpression("g", ["t"]);
var start = new Nonterminal("body");
var grammar = new ExpressionGrammar(start, [start.Produces(Variable("u"))]);
var fSpace = new ExpressionTreeSearchSpace(inputs: f.Inputs, grammar: grammar);
var gSpace = new ExpressionTreeSearchSpace(inputs: g.Inputs);
var formula = f.Call(Mean(Variable("spectrum"))) + g.Call(Variable("temperature"));
var space = ExpressionTreeSearchSpace.ForTemplate(
    formula, [(f, fSpace), (g, gSpace)], inputs: InputSchema.From(trainingData.Inputs));

var local = new ShapeConstraints(InputRegion.ObservedBounds(formalInputs),
    [Shape.IncreasesWith("u")]).On(f);
var final = new ShapeConstraints(InputRegion.ObservedBounds(trainingData.Inputs),
    [Shape.IncreasesWith("temperature")]);
var problem = new SymbolicRegressionProblem(trainingData,
    metrics: [..local.Violations, ..final.Violations, Metrics.MSE],
    searchSpace: space);

var candidate = space.BuildTemplate([(f, identityU), (g, identityT)]);
var scores = problem.Evaluate(candidate);
var model = problem.CreateModel(candidate);
```

Here `identityU` and `identityT` are one-node trees reading their respective formal inputs. Expect a passing local check, a failed final check and zero training error. The model is available for inspection even though strict final selection would exclude it.

The problem evaluates the local rule on the learned body before outer scaling. It evaluates the final rule on the calibrated predictor. Prepare local samples from the formal arguments or explicit points. Never look for a column named u in the outer frame. A behavioral score belongs to the problem and cannot reject a structural edit.

Use the maximum sampled violation per rule or `MaxViolation(scales)` with explicit positive finite scales. Ranking the aggregate before MSE gives feasibility-first ordering. Keeping separate objectives permits Pareto trade-offs. Report-only checks leave the objective count unchanged.

**Final acceptance.** With soft objectives, select by ranking. When a caller explicitly requires passing evidence, retain only models satisfying every requested check at the required level. Insufficient coverage cannot qualify. If none qualifies, report no eligible model among those checked. Distinguish a demonstrated violation from missing evidence. A failed selection says nothing about unexamined candidates.

**Explicit constrained calibration.** For a fixed expression, reduce the constraints to inequalities on slope and intercept. Prefer feasible least squares. For minimum violation, minimize the maximum normalized violation first, then training MSE. Report any residual violation. Recheck the recalibrated predictor before use. Ordinary scoring and parameter refinement keep their [configured scaling policy](regression.md#evaluation-and-calibration).

### Evidence for selected models

Provide immutable finite nonempty closed `Interval` values with outward-rounded operations, intersection, hull and bisection. Share arithmetic between throwing and try forms. A singular division, unsupported operation or imprecise enclosure cannot establish a violation by itself.

Interpret supported expressions and requested derivatives with interval arithmetic. Use actual stored coefficients and the full prediction transform. Subdivide deterministically under a shared box budget. Check conditional boundaries, cross-gap comparisons and required categorical combinations. Count targeted counterexample checks against the same budget.

| `ShapeReport` result | What the caller may conclude                                           |
| -------------------- | ---------------------------------------------------------------------- |
| `SampledPass`        | The tested points passed. Unsampled points remain unverified.          |
| `Proven`             | Sound enclosures establish the requirement on the declared domain.     |
| `Violated`           | A conclusive counterexample or bound establishes failure.              |
| `Inconclusive`       | Coverage, precision, supported operations or budget were insufficient. |

Return ordered results, effective method and shared statistics. Collect bounded detailed evidence on request. Ordinary scoring need not allocate a proof report.
