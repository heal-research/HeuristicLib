# Data, typing and execution

[Overview](README.md) · [Constraints](constraints.md) · [Simulation](applications.md)

## A value describes one observation

`ExpressionType` combines a dtype and an `ArrayShape`. The default is scalar Float64. The observation count belongs to evaluation and column storage. It never participates in broadcasting, reduction or physical dimension inference.

| Expression     | One value        | Stored batch with n observations |
| -------------- | ---------------- | -------------------------------- |
| pressure       | Float64, ()      | (n)                              |
| isActive       | Boolean, ()      | (n)                              |
| channel        | Int32, ()        | (n)                              |
| spectrum       | Float64, (64)    | (n, 64)                          |
| Mean(spectrum) | Float64, ()      | (n)                              |
| image          | Float64, (12, 8) | (n, 12, 8)                       |

Use immutable, contiguous, row-major `NDArray<T>` with structural equality over type, shape and visible elements in logical order. As in NumPy, no dimension has a special meaning: `ArrayShape` is a plain list of dimensions, and only `Series<T>` separates the rows from the shape of one value. Reshapes and consecutive first-axis slices can share storage. `Series<T>.Data` uses the leading axis for rows. Preserve ordinary scalar access. Numeric constraints apply only to operations requiring them. No parallel vector-series hierarchy. Allow an explicit row count without columns for constant models.

Element types come from the fixed list `DType`, not from arbitrary .NET types: `Float64`, `Float32`, `Decimal`, `Int32`, `Int64`, `Boolean`, `String` and `DateTime`. These are the types that CSV files provide. A column of any other type is rejected when it is created. Formulas read only a [part of the list](#operation-contracts).

A `DataSchema` lists columns with name, element type and shape, without observations. The same type describes a table, the inputs of a formula and a fitted model. Read it from a table with `frame.Schema` or declare it for simulation. Bind by name, validate shape and dtype, allow extra columns and reordered inputs. Reject missing required inputs. A prediction model needs only what its expression actually reads. Never learn a replacement schema during prediction.

For arrays, provide construction from flat elements, rectangular arrays, rows and explicit scalars. Only an explicit ownership transfer may take an array without copying. Use one index per dimension. First-axis ranges preserve rank. `GetSubarray(index)` drops the first axis. Use tensor spans for general multidimensional views and copy explicitly when materializing one. Keep existing vector and matrix types independent.

## Operation contracts

- Start with Float64, Int32 and Boolean. Promote Int32 to Float64 by default. Boolean promotion is opt-in. Keep explicit conversions available. Checked integer overflow or impossible conversions must not wrap or silently clip.
- Default broadcasting accepts equal shapes and scalars. Strict requires equal shapes. Full broadcasting aligns trailing axes with singleton expansion. Check intermediate element counts separately from tree limits and workspace sizes.
- Support arithmetic, powers, elementary functions, comparisons, logical operations, element selection and segments. Structural values such as segment endpoints participate in shape propagation. A numeric fit cannot change a shape.
- Include `Sum`, `Prod`, `Mean`, `Min`, `Max`, `Std`, `Var`, `ArgMin`, `ArgMax`, `Norm` and `Dot`. Distinguish elementwise `Minimum` and `Maximum` from reductions. Express axis selection as an argument. An axis is relative to one observation.
- `MinimalOperations` contains addition, subtraction, multiplication and division. `DefaultOperations` appends exponential, logarithm, square root and square. `ExtendedOperations` preserves the order of the [20 base operations](../../src/HeuristicLib/Problems/SymbolicRegression/Symbols/Symbols.cs). `NumericOperations` includes the expanded elementwise numeric catalogue. These groups contain operations. `Symbols.Defaults(inputs)` also supplies terminals.
- `If` accepts one Boolean per observation. Evaluate and differentiate only the selected branch for that row. `Where` selects eagerly, element by element. Use explicit symbolic equality functions. Preserve structural equality for drafts.
- Keep observations independent. For a lagged measurement, prepare the history vector per row, then select an element or reduce a segment. Preserve history boundaries and exclude the current target. Forecasting state belongs to the caller.

## Compilation and evaluation

```csharp
var compiled = candidate.Compile();
compiled.Evaluate(frame, destination);
compiled.Evaluate(inputs, destination, observationCount);
compiled.Evaluate(inputs, destination, observationCount, parameters);
```

Resolve typed overloads and input bindings before the hot loop. Keep compact built-in opcodes and indexed payloads. Bind external CPU functions separately from transferable numeric instructions. Report unsupported operations before execution on a restricted backend. GPU execution is deferred.

Provide a single batch contract for positional numerical work. A single observation is a batch of one. Require an explicit count, exact packed input sizes and sufficient output capacity. Preserve the fast column path and specialize singleton execution internally. Each concurrent call owns its writable workspace. Reuse typed buffers by lifetime and process rows in blocks. Do not attach transient storage to a candidate or retain borrowed spans.

Accept convenient scalar external functions and adapt them once to the execution contract. Infer double for untyped scalar inputs only. Validate general delegate signatures at registration. Use immutable overload declarations and explicit result types for other dtypes. Composed symbols reuse the underlying execution and derivative rules. A custom CPU callback does not automatically provide interval, derivative, dimension or portable execution support.

Keep IEEE floating-point behavior. No protected operations, mandatory whole-vector finite scan or global penalty policy. Keep mathematical domain errors distinct from parameter bounds and selection policy. A temporary positional numerical substitution may test values outside stored bounds. Never fold a parameter because its bounds coincide. An optimizer must respect stored bounds and reject unusable trials.
