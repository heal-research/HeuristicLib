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

Element types come from the fixed list `DType`, not from arbitrary .NET types: `Float64`, `Float32`, `Decimal`, `Int32`, `Int64`, `Boolean`, `String`, `DateTime` and `Category`. These are the types that CSV files provide. A column of any other type is rejected when it is created. Formulas read only a [part of the list](#operation-contracts).

A `DataSchema` lists columns with name, element type and shape, without observations. The same type describes a table, the inputs of a formula and a fitted model. Read it from a table with `frame.Schema` or declare it for simulation. Bind by name, validate shape and dtype, allow extra columns and reordered inputs. Reject missing required inputs. A prediction model needs only what its expression actually reads. Never learn a replacement schema during prediction.

For arrays, provide construction from flat elements, rectangular arrays, rows and explicit scalars. Only an explicit ownership transfer may take an array without copying. Use one index per dimension. First-axis ranges preserve rank. `GetSubarray(index)` drops the first axis. Use tensor spans for general multidimensional views and copy explicitly when materializing one. Keep existing vector and matrix types independent.

### Category columns

A `CategoricalSeries` holds one of a fixed list of names in each row, such as the machine that produced a part. Its `ColumnSchema` lists the names. Text never becomes a category by itself. `DataFrame.ReadCsv` takes single columns or a complete schema, in the style of the R package readr: a category column accepts exactly the listed names, or finds them in the file and sorts them.

- The order of the names has no meaning. There are no missing values, and a name is never empty. [#14](https://github.com/heal-research/HeuristicLib/issues/14) decides about gaps for all columns.
- A formula declares the names that it knows. A table can number them differently or have fewer. A table that lists an unknown one is rejected before the first row.
- To the compiler, a category is a type of value, and its list of names belongs to the type. The position in the list is an ordinary `Int32`. Names are translated once for each table, and a row then costs two array reads.
- Only `Switch` takes a category. It has one child for each listed category and can have one for all others, and it calculates a child only for the rows that need it. A parameter or constant by category is a function that contains such a `Switch`, so it needs no symbol of its own. A symbol outside the library uses `EmitSwitch` of `IExpressionEmitter`.

## Operation contracts

- The calculation follows fixed rules and has no settings. Only the search space restricts what a search creates.
- Start with Float64, Int32 and Boolean. Int32 becomes Float64 where an operation needs it. Boolean values need an explicit conversion. Integer overflow or an impossible conversion makes the evaluation fail. It must not wrap or silently clip. In a search, such a formula counts like one that predicts `NaN`.
- Shapes combine as in NumPy: align the last dimensions of one value, and expand a dimension of length 1. Rows never take part. Check intermediate element counts separately from tree limits and workspace sizes.
- Support arithmetic, powers, elementary functions, comparisons, logical operations, element selection and segments. The last two use the C# syntax `x[3]`, `x[^1]` and `x[10..20]` along the first dimension of one value, in drafts and in text. A position outside the array and an empty segment are errors. A [search chooses positions](search.md#types-that-fit-together) that fit the length of the array. Structural values such as segment endpoints participate in shape propagation. A numeric fit cannot change a shape.
- Equal operands give equal digits, whatever the row, its neighbors, the block and the thread. .NET does not guarantee this for its vectorized functions, so [exponentials, logarithms, powers, trigonometric and hyperbolic functions](../../src/HeuristicLib/Numerics/ElementaryFunctions.cs) are calculated by the library. The same seed then gives the same result on the same computer. Between processors, sums can differ in their last digits, because they depend on the vector width. Another operating system or version of .NET can also change last digits, because functions such as `asin` and `cbrt` still come from .NET. An external function can break the rule.
- Include `Sum`, `Prod`, `Mean`, `Min`, `Max`, `Std`, `Var`, `ArgMin`, `ArgMax`, `Norm` and `Dot`. Distinguish elementwise `Minimum` and `Maximum` from reductions. A reduction covers the whole value of one observation. An axis, relative to one observation, can follow as an argument.
- `MinimalOperations` contains addition, subtraction, multiplication and division. `DefaultOperations` appends exponential, logarithm, square root and square. `ExtendedOperations` preserves the order of the [20 base operations](../../src/HeuristicLib/Problems/SymbolicRegression/Symbols/Symbols.cs). `NumericOperations` appends the other elementwise functions of numbers. `ComparisonOperations` and `LogicalOperations` contain the comparisons and the logic. These groups contain operations. [`Symbols.Defaults(inputs)`](search.md#specify-the-language-once) also supplies terminals and depends on the columns.
- `If` accepts one Boolean per observation. Evaluate and differentiate only the selected branch for that row. If the rows of a block disagree, sort them by condition, run each branch once and restore the order. A fitted parameter never influences a condition, so a fit groups the rows by their branches once at the start. `Where` selects eagerly, element by element. A discrete result, such as a comparison or a rounded number, has no derivative. A search leaves a formula unfitted if a fitted parameter influences one. Parts that no fitted parameter influences need no derivative. Use explicit symbolic equality functions. Preserve structural equality for drafts.
- Keep observations independent. For a lagged measurement, prepare the history vector per row, then select an element or reduce a segment. Preserve history boundaries and exclude the current target. Forecasting state belongs to the caller.

## Compilation and evaluation

```csharp
var compiled = candidate.Compile(frame);     // or a schema, or nothing if every variable is one double per row
ExpressionType type = compiled.ResultType;   // of one row
Series values = compiled.Evaluate(frame);
compiled.Evaluate(frame, destination);
compiled.Evaluate(inputs, destination, observationCount);
compiled.Evaluate(inputs, destination, observationCount, parameters);   // M6
```

Resolve typed overloads and input bindings before the hot loop. Keep compact built-in opcodes and indexed payloads. Bind external CPU functions separately from transferable numeric instructions. Report unsupported operations before execution on a restricted backend. GPU execution is deferred.

Provide a single batch contract for positional numerical work. The numbers follow `DeclaredInputs`, the schema that the formula was compiled with, also for columns that it does not read. Without a schema, they follow the order of `RequiredInputs`. A single observation is a batch of one. Require an explicit count, exact packed input sizes and sufficient output capacity. Preserve the fast column path and specialize singleton execution internally. Each concurrent call owns its writable workspace. Reuse typed buffers by lifetime and process rows in blocks. Do not attach transient storage to a candidate or retain borrowed spans.

Accept convenient scalar external functions and adapt them once to the execution contract. Infer double for untyped scalar inputs only. Validate general delegate signatures at registration. Use immutable overload declarations and explicit result types for other dtypes. A function on arrays receives all rows at once, with the rows as the first dimension, so that it can use vector instructions. Its author must not reduce over the rows. An exception that it throws ends the evaluation, the fit and the search. The guide says so and shows a test that compares all rows at once with each row alone. Composed symbols reuse the underlying execution and derivative rules. A custom CPU callback does not automatically provide interval, derivative, dimension or portable execution support.

Keep IEEE floating-point behavior. No protected operations, mandatory whole-vector finite scan or global penalty policy. Keep mathematical domain errors distinct from parameter bounds and selection policy. A temporary positional numerical substitution may test values outside stored bounds. Never fold a parameter because its bounds coincide. An optimizer must respect stored bounds and reject unusable trials.
