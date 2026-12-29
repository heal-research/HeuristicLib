# Reuse, simplification and applications

[Overview](README.md) · [Genetic editing](search.md) · [Acceptance scenarios](acceptance.md)

## Reuse a fitted fragment

```csharp
var body = candidate.GetExpression(f);
var fragments = body.RootPoint.TraversePreOrder()
    .Select(p => p.ToExpression())
    .Distinct(ExpressionComparers.Structural);
var library = new ExpressionLibrary(fragments.ToArray());
var mutation = new SubtreeMutator {
    Creator = new LibraryTreeCreator(library) {
        Fallback = new GrowTreeCreator()
    }
};
```

For an ordinary candidate, start at `candidate.RootPoint`. For a template, first choose a [stored body](templates.md#inspect-a-candidate) as above. Extraction captures reachable bindings and current values. Extract learned bodies in their formal vocabulary. Renaming inputs is simultaneous, scope-aware and rejects collisions. A library stores a value snapshot of ordinary self-contained expressions in order. Duplicates are retained unless the caller removes them. Operator configuration owns weights and fallback.

Use a library to seed a population, supply a subtree during mutation or inject a donor through unary replacement. Check eligibility at the destination before drawing from eligible entries. Reconcile parameters on transfer. Sampling policy never bypasses grammar, type, budget or rule checks.

For incremental creation, `CanInsert` checks the current state without mutation. `TryInsert` fills one pending position with a complete tree. Preserve grammar alternatives and propagate implications to siblings. Undo restores one atomic insertion. `TryInsertEntry` chooses a library entry without invoking the complete creator's fallback. Keep library selection outside the builder.

## Choosing an occurrence

First determine legal points. Then apply preferences in the declared order. Each ranking stage keeps all top-ranked survivors in their existing order. A tie permits the next stage to discriminate. If none has the preferred property, retain the previous eligible set. A terminal selector returns an index into the surviving candidates. Validate it and translate it to the original occurrence. Keep ordinary single-stage selection fast. Do not store preference metadata on every node.

For example, prefer internal nodes, then prefer occurrences matching a library fragment. If two internal nodes survive and neither matches, choose uniformly between them. A matching leaf eliminated in the first stage stays eliminated. Each `IExpressionPointPreference` ranks the survivors. The final `IExpressionPointSelector` chooses among them. The implementation translates the selected index.

Occurrence identity uses a tree version and path. Ordinary candidate equality includes current values. Structural comparison ignores adjustable values while preserving fixed data, declaration identity and sharing relationships. Recognition reports overlapping and nested matches. It does not record where a fragment originated.

## Simplicity is a separate choice

Length and depth describe structure. Report parameter count, weighted cost or a nesting-sensitive recursive score as explicit metrics. Distinguish stored bodies from expanded arithmetic. Document the logarithmic scoring convention and fallback for custom symbols before publishing numbers. Remove the ambiguous tree `Complexity` alias.

Simplification is an explicit immutable transformation. Check typing, dimensions, numerical semantics, parameter identity and final membership. Work on one stored body at a time without rewriting the fixed template. A fitted parameter currently equal to zero can change later. Replacing its entire product with a fixed zero would destroy a degree of freedom. Even a fixed zero times an infinite value needs IEEE-aware handling.

## Use expressions outside regression

For a pendulum, evolve the acceleration function of angle and angular velocity. Compile the candidate once. At each integration stage send one packed state as a batch of one. The caller integrates to observation times and compares simulated and observed angles. A local squared-error callback can fit the canonical continuous parameter vector without modifying the tree at each trial.

The expression runtime never owns the trajectory, time stepping, missing observations or loss. Keep arbitrary callbacks local to execution. Check failure, cancellation and repeated independent solves. A direct regression on measured accelerations and a fit to simulated angles optimize different quantities.

## Deliberate limits

Keep ordinary linear scaling, direct solvers and `ParameterFittingProblem` in scope. Defer generalized variable projection and `solver.AsAlgorithm(creator)`. A solver adapter can be reconsidered when a caller needs to run a specialized numerical solver through the full algorithm infrastructure.

Defer GPU execution, native cross-row expressions, ragged values, recursive learned definitions, automatic unit conversion, grammatical evolution, adaptive libraries, general graph execution, equality saturation, statistical model selection including MDL, and variable-count multi-gene operators. These ideas do not require new public abstractions in this change.
