# Search spaces, grammars and variation

[Overview](README.md) · [Templates](templates.md) · [Constraints](constraints.md)

## Specify the language once

```csharp
var inputs = InputSchema.From(data.Inputs);
var space = new ExpressionTreeSearchSpace(
    inputs: inputs, maximumLength: 25, maximumDepth: 8,
    symbols: [..Symbols.Defaults(inputs), Symbols.Sine]);

var stricter = space with { MaximumLength = 15 };
```

Here the input schema is known, so the collection spread can expand the defaults immediately. The [estimator](regression.md#estimator-integration) binds its inputs later, during fitting.

An omitted catalogue with known inputs selects the complete data-dependent defaults. An explicit catalogue contains exactly the given declarations, including terminals. A list of only addition and multiplication cannot terminate a tree. The schema describes available columns. It does not silently introduce terminals. Retain the single `symbols` argument. No `FromSymbols` alias or competing lists of operations and additions.

Order matters for deterministic sampling. Keep symbol selection weights separate from weights inside a variable group. Changing sampling weights must not invalidate an admitted tree. Unrestricted membership retains aggregate coverage of operations, inputs and constant kinds. Rebuild dependent samplers when weights change. Reconstruct the catalogue when changing symbols unless dependent weights and indexes can be reconciled safely.

One `ExpressionTreeSearchSpace` owns the hard limits and optional `Grammar`, `Dimensions` and `Rules`. Its ordinary root must be internally well typed. `ForResult` intersects a consumer's result requirement with existing restrictions. It may apply an allowed promotion and must preserve the required shape. Reject proven contradictions. Never weaken a requirement that was already present.

## First restricted example

```csharp
var model = new Nonterminal("model");
var input = new Nonterminal("input");
var grammar = new ExpressionGrammar(model, [
    model.Produces(model + model),
    model.Produces(Log(input)),
    model.Produces(input, weight: 3),
    ..input.ProducesAny(Variable("x"), Variable("y"))
]);
```

The last line spreads two alternatives into the production list. The language permits `log(x) + y` and rejects `log(x + y)`. A grammar constrains actual structure. It cannot grant an operation missing from the symbol catalogue.

- Scope ordinal nonterminal names to a grammar. A nonterminal may occur in an authored pattern. Ordinary expression construction must reject unresolved categories.
- Keep authored productions and weights. Normalize nested patterns to private categories. Compute alias closure and **all** matching categories bottom-up. Expose only public matches. Match fixed values and declarations independently of adjustable values. Keep derivations outside candidate nodes.
- Diagnose undefined references, unproductive starts and unsupported alias cycles. Productive recursion must consume real nodes. Check declaration compatibility and budgets when binding.
- Preserve correlations. If the alternatives are `pair(A,B)` and `pair(C,D)`, choosing A rules out D. Independently unioning the permitted children would admit invalid candidates.

## Three different lifetimes

| Handle                           | Lives for                                | Answers                            |
| -------------------------------- | ---------------------------------------- | ---------------------------------- |
| `ExpressionPoint`                | One complete tree version                | Which occurrence is this?          |
| `ExpressionPlacement`            | One immutable destination context        | Which replacements are legal here? |
| `ExpressionTreeBuilder.Position` | While attached to a construction attempt | What is assigned or possible next? |

1. Start with `GetRootPlacement()` or derive placement from a destination. Exclude the outgoing occurrence by path. Retain context from ancestors, siblings, other bodies and parameter scopes.
2. Combine top-down requirements with bottom-up matches. Reserve minimum completion costs for pending branches at the remaining depth. Keep dtype, shape, structural choices, grammar alternatives and dimensions correlated.
3. Explicit expansion supplies a symbol and any required typed data. Draw no randomness. Keep every compatible alternative. Random expansion chooses one viable authored alternative by relative weight and adds one actual node. Do not multiply weights by the number of internal derivations.
4. Expose live read-only pending positions, allowed symbols, names, projected minimum length and traversal. Reading a value cannot sample it. Restrict a draw to eligible choices before applying preferences. A preference can narrow a legal set, never enlarge it.
5. Reject partial choices only on demonstrated impossibility. Failure leaves state unchanged. Undo reverses a whole successful expansion or insertion, including changed sibling constraints. Refresh position queries after each edit. The creator owns bounded backtracking.
6. Reconcile scoped bindings and validate the completed result exactly. Joint edits require a joint check. Partial viability is no guarantee of completion.

### Editing in context

```csharp
var placement = problem.SearchSpace.GetPlacement(destination);
if (placement.TryReplace(donor, out var child)) {
    // The complete replacement is legal in the recipient.
    return child;
}
return parent;
```

In the example grammar the placement inside `Log` can accept a variable but cannot accept a sum. The same donor may be legal at the root. When a node keeps its children, its allowed replacements depend on the actual children. This is a different query from filling an empty builder position.

## Operators

Grow and Full create subtrees and can serve the ordinary creator role. Full requires equal leaf depth and ramps over feasible depths. Target length is a preference within hard budgets. Ramped half-and-half schedules creation across a population. Custom creators use the builder without knowing grammar internals.

Crossover chooses a destination first, then an eligible donor occurrence. Preserve ordinary internal-node preferences and the unchanged first parent on failed selection. Node replacement checks the retained children. Support terminal shrink, child promotion and insertion that preserves the selected occurrence exactly once. Repair is explicit, bounded and structural. It gives no guarantee of semantic equivalence. Keep retries at the caller's discretion.

Structural `ExpressionRule` declarations combine conjunctively. Support argument restrictions, ancestor and nesting limits, required variables and occurrence counts. Custom rules perform deterministic full checks and may reject proven impossible partial states. Report violations on demand. Keep efficient propagation private. Detect unrestricted placements early and avoid enumerating alternatives, materializing filtered lists or switching operator types in ordinary GP.
