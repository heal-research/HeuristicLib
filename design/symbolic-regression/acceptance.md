# Acceptance scenarios

[Overview](README.md) · [Implementation order](implementation.md)

Each scenario must be demonstrated by the integrated code. Earlier standalone experiments establish feasibility only. The pass conditions below also define the minimum examples to keep after the working material is removed.

## S1 Ordinary regression

1. Create a seeded population, edit candidates and refine coefficients. Retain the original parent trees and parameter vectors. Round-trip fixed and adjustable literals, including a shared name.
2. On two or more distinct training values, score raw `z = 2x` against `y = 1 − 6x`. Expect calibrated intercept 1 and slope −3. At held-out `x = 3` raw evaluation gives 6 and the fitted model gives −17. Require training MSE near zero within the chosen floating-point tolerance.
3. Re-evaluate the printed and exported formula. Require the same predictions with reordered columns and no access to the training frame. Test scaling disabled and a constant raw expression separately.
4. Under the same settings and seeds compare ML fitting with explicit optimization. Verify concurrent fits with independent streams, earlier-model independence, cancellation, and the [ordinary performance budget](performance.md).

## S2 Constrained composition

Begin with `log(variable)`. Reject `log(constant)` and `log(composite)`. Changing production weights alone must preserve membership. Test overlapping categories, correlated siblings, failed expansion and undo. Compare every successful creation and edit to a complete membership check. Demonstrate bounded failure with an impossible budget.

Then fit `f(mean(spectrum)) + g(temperature)`. Give f its own grammar and a local behavior rule. Require compatible result dimensions and a monotonic final model. Supply one body as a warm start and generate the other. Mutate a targeted body without disturbing the other. Preserve a legal complete model and reject incompatible replacements. Test a reversed derivative sign after negative scaling. Check disconnected regions, insufficient samples, a verified violation, a proven bound and a budget-limited inconclusive result.

Prepare history vectors using only observations available at prediction time. Compare full-batch, shuffled and singleton predictions for the same windows. Exclude the current target.

## S3 Shared parameters

For `f(before) − f(after) + g(p)`, share one f. With local length caps 7 and 5 and joint cap 9, accept lengths (7, 1) and reject (1, 7). Widening a limit must retain valid candidates and lookup. Reject conflicting signatures. Count each stored definition once.

Fit two Gaussian occurrences independently, then jointly. Compare explicitly shared parameters to independent same-named locals in different scopes. Check reverse derivatives against central differences at smooth interior points. Select a subset, retain unselected values and enforce inclusive bounds. Verify the resulting coordinate order after extraction and transfer. Include the case of a retained shared recipient binding with a different donor value.

## S4 Categories and outputs

Use a coefficient indexed by material and a shared function in two named outputs. Permute category codes, keep label identity, preserve unobserved values on subsets and test an unknown label. Exercise one categorical restriction and a combination with incomplete verification coverage. Fit jointly. Check per-target prediction, aggregated loss, opt-in calibration and constant-target handling. Distinguish two named scalar targets from a single vector result. Demonstrate fixed-count multi-gene composition with at least two ordinary algorithms.

## S5 Transfer and custom operations

Define one composition and one external function. Test non-default dtype, explicit conversion, singleton broadcasting, incompatible shapes and a numerically invalid inactive branch. Show a missing derivative is diagnosed only when needed. Extract a parameterized fragment and rename inputs simultaneously. Insert into a valid placement. Reject an incompatible donor without changing the recipient. Verify undo restores sibling requirements.

Exercise stacked preferences where the first stage ties and the second chooses. A losing or illegal point cannot re-enter. Verify structural recognition across parameter changes, reject different sharing relationships and check simplification preserves current semantics and tunable coordinates.

## S6 Simulation loss

Use `θ′ = ω` and synthetic `ω′ = −4 sin(θ) − 0.2 ω`. Supply the learned acceleration as a compiled function to an external integrator. Evaluate successive states as batches of one. Compare simulated angles at measurement times with higher-accuracy reference data. Fit the two coefficients using trajectory residuals and no direct acceleration targets.

Verify that the matching equation beats no-drag and linear approximations on a trajectory with a non-small initial angle. Include invalid steps and cancellation. The model must remain independent of the integrator. Differentiating through the integrator is outside this scenario.
