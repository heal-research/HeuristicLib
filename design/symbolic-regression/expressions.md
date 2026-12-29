# Expressions, symbols and binding

[Overview](README.md) · [Data and execution](execution.md) · [Template calls](templates.md)

## Representation

An `ExpressionDraft` is authoring syntax. Resolve it against declarations and an input schema before execution. `ExpressionTree` is an immutable candidate. Cache length, depth and structural hash. Replace only the edited path and affected bindings. Reuse unchanged subtrees without changing either parent. A macro can remain one genetic node and expand into multiple instructions.

`ExpressionPoint` identifies one occurrence in a particular tree version. Even if siblings reference the same node, the two positions differ. Reacquire points after edits. Extract via a point when a subtree needs surrounding bindings. Reject overlapping simultaneous replacements. A compiler cache, inferred grammar category or training score cannot affect tree equality.

| Concept                                           | Responsibility                                                                                    |
| ------------------------------------------------- | ------------------------------------------------------------------------------------------------- |
| `Symbol`                                          | Immutable declaration, arity, creation, initialization, perturbation policy and semantic identity |
| `Symbol<TNodeValue>`                              | Adds typed data stored at an occurrence                                                           |
| `ExpressionNode` and `ExpressionNode<TNodeValue>` | Immutable occurrence, ordered children and optional typed payload                                 |
| `FunctionSymbol`                                  | Child-only operations, including built-ins and compositions                                       |
| `ExternalFunctionSymbol`                          | User-supplied numerical overloads                                                                 |
| `ExpressionPoint`                                 | Context-dependent inspection, extraction and editing                                              |

Remove `OperationSymbol`. Use `Arity` for branch tests and placement for legality. Arity and stored data are independent. A Gaussian may have one child and local mean and width. A variable may store a string and return a vector. Choose specialized storage internally. Symbols create nodes for explicit and random inputs.

## Fixed and adjustable quantities

```csharp
var x = Variable("x");
var y = Variable("y");
var a = Parameter("a", 1.0);
var offset = Parameter(0.0);
var draft = a * x + a * y + offset + offset + Constant(2.0);
```

This has three adjustable coordinates. Both uses of `a` resolve to one binding. Each anonymous offset gets its own. The literal is fixed. Ordinary draft reuse is occurrence-based. Initialization and inclusive bounds are separate settings. Allow bounds at creation. Use `WithBounds` to change a declaration. Reject incompatible bounds and conflicting same-scope declarations.

- `Constant(2)` is fixed Int32. `Parameter(2)` is an adjustable integer. Use `2.0` for continuous fitting. Boolean constants are legal.
- A declaration stores policy. A candidate owns the current values. Store anonymous values at their nodes, symbol-local values in their enclosing occurrence and outer shared values at tree scope. Named parameters in a composed symbol are local to each occurrence of its definition. To share across occurrences, pass a shared argument.
- A retained recipient binding wins on compatible crossover. Otherwise import the donor value. Mutation reuses a binding or initializes it once. Drop the binding on last removal. Reject incompatible declarations before committing the edit.
- Fixed values and structural data affect matching. Changing the fitted value of a parameter leaves its declaration and its admissibility intact, subject to bounds. Preserve the difference between independent and shared bindings during formatting, transfer and persistence.

## Authoring and inspection

Use `Symbols.Define` for a composition expressed through other symbols (`FunctionSymbol`). Use `Symbols.Function` for an external calculation supplied by the caller (`ExternalFunctionSymbol`). Prepare a definition once where possible. Calling a definition again must not register callbacks or mutate a symbol. Use input-first `Call` on the relevant concrete declaration. Keep the typed `ExpressionDraft.Apply<TNodeValue>` entry for custom payloads. Validate arity, types, structural values and declaration resolution. Do not silently choose between ambiguous declarations.

```csharp
var entries = candidate.GetParameters();
ExpressionParameterSelector selected = gaussian.Parameter("mean").In(f);
var bothBodies = new[] { f.Parameters, g.Parameters };
```

`GetParameters` returns `ValueArray<ExpressionParameter>`. Inspect entries with LINQ. `GetParameter` returns an entry. Preserve canonical binding order when copying values, bounds and gradients, including typed vectors and caller buffers. `ExpressionParameterSelector` identifies bindings by declaration and scope. In the example, select only Gaussian means inside f, or use `bothBodies` to fit all eligible parameters of f and g jointly. Union deduplicates bindings, including nested definitions. Reject contradictory scopes or explicitly empty selections. A valid selector with no matching parameter skips the solve. Omitting selectors includes all eligible bindings, including template-owned values. Structural targeting and numerical selection are independent.

**Migration hazard.** At the base revision, `ExpressionDraft.Constant(double)` creates an evolvable value. Port intended adjustable uses to `Parameter` before changing the meaning of `Constant`. See [migration checks](implementation.md).
