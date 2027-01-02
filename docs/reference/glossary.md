# Glossary

The glossary defines the concepts HeuristicLib is built on. The [guide](/guide/using) and the [reference](/reference/) cover the algorithms, representations and problems built with them.

Each heading below names a **canonical term**. Related terms may be aliases or have a narrower meaning. Follow the links between definitions or [see how the concepts fit together](/guide/).

<PageLookup label="Find a term" example="Try resolution scope or mutator" />

## Fundamental concepts

### Problem

A problem defines the optimization task that an algorithm operates on.

A problem defines the search space, the evaluation semantics that produce an objective vector, the objective directions and the concrete data or parameters needed for evaluation.

The search space and objective stay fixed for a problem object's lifetime. Mutable instance data may change, as in a dynamic problem. Algorithms and operators bind their executors to that problem object during construction.

See [Candidate](#candidate), [Evaluation](#evaluation), [Objective](#objective), [Problem instance](#problem-instance), [Search space](#search-space).

### Candidate

A candidate is the algorithm facing object that algorithms search for and operators create, transform, evaluate, select or replace.

Candidates are the values that algorithms and operators manipulate directly. Use candidate when precision matters around unevaluated or intermediate values. Candidate does not imply that the value is good, final, feasible in the broader domain sense, or already evaluated.

Related terms:

- `Evaluated candidate`: a candidate paired with the objective vector produced by evaluating it. Use it when the distinction between the searched object and its evaluation matters. An evaluated candidate is not necessarily final, optimal, or selected for future search steps.
- `Genotype`: a candidate that a [decoder](#decoder) maps to a candidate of the problem. Use it when the searched value differs from the value the problem evaluates.
- `Solution`: `Alias`. Use in user-facing or domain-facing prose when the candidate is discussed as a possible answer to the problem. Avoid solution when the distinction between unevaluated and evaluated candidates matters.

See [Representation](#representation), [Search space](#search-space), [Search state](#search-state).

### Search space

A search space is the algorithm-facing domain of valid candidates.

The search space defines which candidates algorithms and operators may create, transform, and evaluate. It is not necessarily the same as the broader domain-facing solution space. Their relationship depends on the representation used for search.

Related terms:

- `Solution space`: the domain-facing space of possible answers to a problem. It is related to, but not a synonym for, search space.

See [Candidate](#candidate), [Problem](#problem).

### Evaluation

Evaluation is the act of obtaining an objective vector for a candidate: applying the problem's evaluation semantics to it.

The evaluator is the operator role that performs evaluation for an algorithm. Use evaluation for the act and evaluator for the role.

See [Candidate](#candidate), [Objective](#objective), [Operator roles](#operator-roles).

### Objective

An objective says what better means for a problem. Evaluating a candidate produces an objective vector: an ordered vector of numeric objective values, one for each objective. A single-objective problem has one objective value and a multi-objective problem several.

The objective directions are the ordered directions, aligned with an objective vector by position, that say for each objective value whether lower or higher is better. Comparing two objective vectors does not by itself determine which one is better. The comparison must use the objective directions or another explicit comparison rule. Directions alone do not define a full ordering when there are several objective values, so a multi-objective problem may need an additional comparison rule.

Related terms:

- `Objective values`: `Alias`. Prose alias for objective vector when the vector shape is not important.
- `Loss`: related term for an objective value that is normally minimized.
- `Score`: related term for an objective value that is normally maximized.
- `Fitness`: evolutionary-algorithm-flavored related term for objective value or objective vector. Fitness usually implies higher is better, but its direction should still be explicit.
- `Quality`: broad related term for objective value or objective vector. Prefer objective value or objective vector when precision matters.

See [Candidate](#candidate), [Evaluation](#evaluation), [Problem](#problem).

### Algorithm

An algorithm defines a reusable search process through an algorithm configuration and its executors, constructed within a run.

In a run, an algorithm executor advances search state until the run stops. It holds its resolved child executors, and its own fields hold private execution data. One shot algorithms are still algorithms: they produce a search process with a single state.

Use algorithm for the reusable configuration unless the text explicitly says algorithm executor.

Related terms:

- `Search algorithm`: `Avoid` as the default term for every HeuristicLib algorithm. Use search terminology for the state and the search space, and prefer algorithm, optimization algorithm, metaheuristic, or a more specific algorithm family.

See [Configuration](#configuration), [Executor](#executor), [Iteration](#iteration), [Meta-algorithm](#meta-algorithm), [Operator](#operator), [Run](#run), [Search state](#search-state).

### Operator

An operator is a reusable building block that an algorithm or another operator calls to perform one named operation in the search process.

An operator does not own the overall search process or define the run's stream of search states. Use operator for the reusable configuration unless the text explicitly says operator executor.

See [Algorithm](#algorithm), [Configuration](#configuration), [Executor](#executor), [Operation](#operation), [Operator roles](#operator-roles).

### Operator roles

Operator roles are the named categories of work that operators perform inside algorithms and other operators.

Use operator role names when discussing the responsibility of an operator. Use concrete operator type names only when discussing a specific implementation.

See [Creator](#creator), [Crossover](#crossover), [Evaluator](#evaluator), [Interceptor](#interceptor), [Mutator](#mutator), [Operator](#operator), [Refiner](#refiner), [Replacer](#replacer), [Selector](#selector), [Terminator](#terminator).

#### Creator

A creator is the operator role that creates candidates that are valid for the provided search space.

See [Candidate](#candidate), [Operator](#operator), [Search space](#search-space).

#### Evaluator

An evaluator is the operator role that obtains one objective vector for each input candidate, in input order. Pairing the objective vectors with the input candidates produces evaluated candidates.

See [Candidate](#candidate), [Evaluation](#evaluation), [Objective](#objective), [Operator](#operator), [Refiner](#refiner).

#### Selector

A selector is the operator role that selects evaluated candidates, usually as parents for later variation.

Selection decides which evaluated candidates participate in the next operation. It does not create offspring by itself and does not decide the next population unless the algorithm explicitly uses it that way.

See [Crossover](#crossover), [Mutator](#mutator), [Operator](#operator), [Replacer](#replacer).

#### Crossover

A crossover is the operator role that combines parent candidates into offspring candidates.

Use crossover for variation that depends on two or more parents. Use mutator for variation that perturbs existing candidates without combining multiple parents.

See [Mutator](#mutator), [Operator](#operator), [Selector](#selector).

#### Mutator

A mutator is the operator role that perturbs candidates to create variation.

Use mutator for changes derived from existing candidates. Use creator when candidates are generated without depending on parent candidates.

See [Creator](#creator), [Crossover](#crossover), [Operator](#operator).

#### Refiner

A refiner is the operator role that works on existing candidates to improve a chosen aspect of them, such as fitting candidate parameters, repairing invalid candidates, simplifying representations or applying local improvement.

A refiner may use an evaluator when objective values guide the refinement. Continuing the search with the refined candidate is Lamarckian refinement. Refinement evaluation instead evaluates a temporary refined candidate and associates its objective vector with the original candidate, providing Baldwinian refinement.

See [Creator](#creator), [Evaluator](#evaluator), [Mutator](#mutator), [Operator](#operator).

#### Replacer

A replacer is the operator role that chooses the evaluated candidates that form the next population or survivor set. The algorithm decides how many offspring it creates, and the replacer chooses the survivors for whatever number it receives.

Do not use replacer as a synonym for selector. A selector usually chooses parents or inputs for another operation, while a replacer chooses survivors after previous candidates and offspring are available.

See [Operator](#operator), [Selector](#selector).

#### Terminator

A terminator is the operator role that decides whether execution should stop after observing a produced search state.

The owner of the terminator determines whether this means algorithm-owned termination or external early stopping.

See [Operator](#operator), [Search state](#search-state), [Termination](#termination).

#### Interceptor

An interceptor is the operator role that transforms a produced search state before it is yielded or observed by state based stopping logic.

Use interceptor for state post processing. Do not use it for read-only analysis. Use observation or analyzers for that.

See [Analyzer](#analyzer), [Observation](#observation), [Operator](#operator), [Search state](#search-state).

### Configuration

A configuration is a reusable object that users set up before execution, such as an algorithm or operator.

A configuration is immutable data: settings, child configurations and wrappers. It holds no live executor, result or mutable data, which belong to executors and run results.

Use more specific terms when the context benefits from them:

- `algorithm configuration`
- `operator configuration`

See [Algorithm](#algorithm), [Configuration graph](#configuration-graph), [Executor](#executor), [Operator](#operator), [Run](#run).

### Executor

An executor is the runtime object that performs the operations of an algorithm or operator, such as mutating or evaluating candidates or advancing a search. A configuration creates it during a run, and `IExecutor` is its common interface. It holds the resolved child executors and its private mutable fields.

One executor can support several operations and receive many invocations. Each construction has independent private fields. The term gives the object no scheduling, threading, disposal or run-lifecycle responsibilities.

Use executor for the callable runtime object, operation for the action it supports and invocation for one actual call.

See [Configuration](#configuration), [Operation](#operation), [Run](#run).

### Run

A run is the object that owns one logical execution.

An `AlgorithmRun` executes one algorithm configuration on a problem. Child algorithms and operators participate in the run of the algorithm the user started, unless they are explicitly started as separate runs.

See [Algorithm](#algorithm), [Executor](#executor), [Run result](#run-result), [Search state](#search-state).

### Search state

A search state is the public state value produced by an algorithm while it searches a search space.

Search states describe the visible progress of a search process, such as the current evaluated candidate or current population. They may be streamed, inspected, analyzed, or returned as the final state of a run.

Search state is the public value representing search progress. Executor fields are machinery used to produce that progress.

See [Candidate](#candidate), [Executor](#executor), [Run](#run), [Search space](#search-space).

### Run result

A run result is data that a run collects and owns, such as an analyzer's collected data or a clock reading. Read it with `run.Result(configuration)`, which finds it by configuration reference. It is created at the first lookup and remains available after the run stops or fails.

A run result belongs to the run as a whole, not to an individual executor or call, and independent runs have separate results.

See [Analyzer](#analyzer), [Clock](#clock), [Run](#run).

### Random number generator (RNG)

A random number generator is the explicit source of randomness passed to algorithms, operators, problems, and execution helpers.

Drawing random values from an RNG changes its state, so draw order matters. Forking an RNG creates deterministic child RNGs without drawing random values from the parent. A user-provided seed creates the root RNG.

See [Experiment](#experiment), [Run](#run).

## Composing and running

### Configuration graph

A configuration graph is the graph of reusable configuration nodes connected by references.

A configuration node is a configuration considered as a node in that graph. Its identity is the configuration object's reference, not its value equality or one occurrence along a caller path, so several configurations may refer to the same child node. Configuration is accepted shorthand for configuration node when the context is clear.

Use graph rather than tree because the same configuration object may be shared from more than one place. Do not use DAG as the glossary term. Ordinary configuration graphs are expected to be acyclic, but the glossary term should not encode that stricter shape.

See [Child operator](#child-operator), [Configuration](#configuration), [Resolution scope](#resolution-scope), [Substitution](#substitution).

### Parameter

A parameter is a declared property of a configuration. Its descriptor supplies the name and instructions for reading its value or creating a configuration with a replacement value. The configuration stores the value.

See [Configuration](#configuration), [Parameter grid](#parameter-grid), [Parameter path](#parameter-path).

### Expression parameter

An expression parameter is an adjustable number of a symbolic expression, which mutation and fitting may change. `Symbols.Parameter` declares its start, bounds and mutation, and the expression holds its current value. It is not a [parameter](#parameter) of a configuration: `GetParameters` of an expression lists numbers of a candidate, and `GetParameters` of a configuration lists its settings.

See [Candidate](#candidate), [Parameter](#parameter), [Refiner](#refiner).

### Parameter path

A parameter path names a parameter from a root configuration through the parameters that hold its configuration, such as `Mutator.MutationStrength` or `Algorithms[1].PopulationSize`. Each step of a `ParameterPath` is a parameter descriptor, which requires a configuration that declares it, or a name, which matches the parameter of that name on whichever configuration is there. A path composed only from descriptors has compile-time types as a `ParameterPath<TRoot, TValue>`, and a string is a path of names only. Paths address settings for experiments, interop and user interfaces; C# code that changes a configuration uses properties and `with`. A path locates a configuration node, so setting a value changes that node wherever the graph holds it.

See Configuration node, [Parameter](#parameter), [Parameter grid](#parameter-grid).

### Validation location

A validation location says where a finding was made, such as `root.Mutator` in a configuration document or `ChildOperators[1].Moves` in a configuration graph. It is a list of names, indices and keys. It can name an input that does not exist, so it is not a parameter path.

See [Parameter path](#parameter-path).

### Substitution

A substitution is a rewrite applied while building a configuration, such as placing an analyzer or a wrapper around selected nodes. It is never stored or serialized: persist the ordinary configuration it produced, which contains the nodes it placed.

A substitution selects its targets by reference, by type or by predicate and matches them against the graph it received. `Substitute` returns the rewritten configuration, and `CreateRun` applies substitutions for that run only.

See [Configuration graph](#configuration-graph), [Invocation wrapper](#invocation-wrapper), [Substitution group](#substitution-group).

### Substitution group

A substitution group holds substitutions that belong together, such as the parts of an analyzer. A part may itself be a group. A group containing itself is an error. Later parts sit closer to their targets.

See [Analyzer](#analyzer), [Clock](#clock), [Substitution](#substitution).

### Shared configuration

A shared configuration is a configuration selected with `Sharing`. Sharing applies to any execution node, such as an algorithm or operator executor, an adaptation, a counter or a duration. The nearest scope that shares a configuration owns its node, and every request for it from that scope or below receives it, with its private fields and resolved children.

Without sharing, an ordinary node belongs to the requesting scope and a run result, such as a counter, to the root, so sharing a counter gives the sharing scope a count of its own. The configuration reference identifies what is shared.

See [execution resolution](/contributing/architecture/execution-resolution#shared-configurations).

See [Configuration](#configuration), [Executor](#executor), [Resolution scope](#resolution-scope).

### Resolution scope

A resolution scope resolves configurations to executors and other runtime objects during a run and holds them for its lifetime. It keys an executor by configuration and problem reference.

A child scope inherits explicit sharing while constructing independent executors for other configurations.

See [execution resolution](/contributing/architecture/execution-resolution) for state, construction and observation rules.

See [Configuration](#configuration), [Executor](#executor), [Run](#run), [Run result](#run-result), [Shared configuration](#shared-configuration).

### Composition

Composition builds an algorithm or operator from other configurations, for example by running them in sequence, choosing among them, repeating them or limiting their work. A configuration that does so declares its children.

See [Child operator](#child-operator), [Configuration graph](#configuration-graph), [Meta-algorithm](#meta-algorithm).

### Meta-algorithm

A meta-algorithm is an algorithm whose search process is defined by coordinating one or more child algorithms.

A meta-algorithm is still an algorithm: it produces search states as part of a run and may be used wherever an algorithm is expected. The distinction is that a meta-algorithm coordinates algorithms, not just operators.

Do not confuse a meta-algorithm with an experiment. A meta-algorithm composes child algorithms inside one run. An experiment coordinates multiple independent runs.

Related terms:

- `Composed algorithm`: descriptive related term. Prefer meta-algorithm for the canonical concept.

See [Algorithm](#algorithm), [Cycle](#cycle), [Experiment](#experiment), [Run](#run), [Turn](#turn).

### Iteration

An iteration is one search state an algorithm yields. A call that yields no search state, such as a turn in which the inner algorithm yields nothing, has no iteration.

An algorithm counts its iterations per call, from 1. The count restarts when a meta-algorithm calls the algorithm again, whether its executor is fresh or reused. A clock over the iterations keeps counting across calls.

See [Algorithm](#algorithm), [Clock](#clock), [Search state](#search-state), [Turn](#turn).

### Cycle

A cycle is one pass of `CycleAlgorithm` over its inner algorithms, running each once in order.

See [Meta-algorithm](#meta-algorithm), [Turn](#turn).

### Turn

A turn is one call of an inner algorithm by `CycleAlgorithm`. A cycle has one turn per inner algorithm, and a turn may yield no search state. The inner algorithm's `Calls` observe turns.

Related terms:

- `Activation`: `Avoid` as a name for this concept. Activation describes any meta-algorithm starting an inner algorithm.

See [Cycle](#cycle), [Iteration](#iteration), [Meta-algorithm](#meta-algorithm).

### Termination

Termination is the stopping of a run or algorithm stream after a produced search state or because the algorithm cannot produce another search state.

Distinguish algorithm-owned termination from external early stopping. Algorithm-owned termination is part of the algorithm's own search process. External early stopping is applied around an algorithm or meta-algorithm stream, such as a wrapper that stops after a maximum number of yielded states, elapsed time, or observed operator work.

A terminated run is complete and yields no further states, whichever criterion ended it. Passing its last search state to another run starts a new run.

See [Algorithm](#algorithm), [Cancellation](#cancellation), [Meta-algorithm](#meta-algorithm), [Pause](#pause), [Run](#run), [Search state](#search-state), [Terminator](#terminator).

### Pause

A run is paused when a pause is requested or its consumer stops asking for the next search state and leaves the stream. The iteration in progress finishes first, and its state is delivered. The same run can continue later, exactly where it left off.

See [Cancellation](#cancellation), [Run](#run), [Termination](#termination).

### Cancellation

Cancellation is the abandoning of a run in the middle of its work because the cancellation token passed when it was created was canceled.

A canceled run throws and cannot continue. Distinguish it from termination, which ends a run with a valid last search state. A terminator that listens to a cancellation token terminates the run.

See [Pause](#pause), [Run](#run), [Termination](#termination).

### Adaptation

An adaptation is an optional link that applies a runtime value to an operator's configured base value, such as scaling a mutation strength while a run progresses.

An adaptation configuration resolves to an `IAdaptation`, the execution node that applies the runtime value. The configuration uses reference equality: the same instance links readers and writers to one runtime value within a scope. Share the adaptation when its value must survive child scopes, including when sharing a mutator that reads it. Independent runs create independent values.

See [Configuration](#configuration), [Parameter](#parameter), [Resolution scope](#resolution-scope).

### Analysis

Analysis observes a run and collects data about it without changing what the run computes. Observations, counters and timers capture what happens, and analyzers collect results from them. Other code may use observations and counters, for example to stop on a budget.

See [Analyzer](#analyzer), [Clock](#clock), [Observation](#observation), [Trace](#trace).

### Analyzer

An analyzer defines what a run collects from observations and how the observation wrappers are placed. A result-producing analyzer is an immutable configuration that creates one run result for each run, read with `run.Result(analyzer)`. It is a substitution group: pass it to `CreateRun` to analyze one run, or place it with `Substitute` to keep it in the resulting configuration.

Reusing an analyzer across runs keeps their data independent. A trace analyzer records a history of values. Other analyzers, such as [best-so-far](/guide/execution/observability-and-analysis#best-so-far-selection-and-placement) and [aggregate](/guide/execution/observability-and-analysis#accumulating-analyzers) analyzers, are covered in the [analysis guide](/guide/execution/observability-and-analysis).

Use Roslyn analyzer for compiler diagnostics when the context could be ambiguous.

See [Observation](#observation), [Observation source](#observation-source), [Run result](#run-result), [Substitution group](#substitution-group), [Trace](#trace).

### Trace

A trace is an ordered history of values that a trace analyzer records while a run executes. Each entry holds an analyzed value and the clock readings recorded with it. A trace reads each observation through one function, and an immutable retention policy decides which entries it keeps.

Do not use series for this concept. In HeuristicLib, `Series<T>` is a named column in tabular data ([Data and machine learning](/guide/domains/data-and-machine-learning#represent-regression-data)).

See [analysis of algorithm runs](/guide/execution/observability-and-analysis) for retention policies and ranking.

See [Analyzer](#analyzer), [Clock](#clock), [Observation source](#observation-source), [Run result](#run-result).

### Clock

A clock supplies a typed measurement (`IClock<TTime>`), such as elapsed time, a cumulative evaluation count or an environment version. Its reading is a run result. Reading it leaves the computation unchanged. A trace records the readings of its chosen clocks. A trigger can use a change in a reading to decide when to act.

See [analysis of algorithm runs](/guide/execution/observability-and-analysis) for clock placement, equality, counters and durations.

See [Iteration](#iteration), [Run result](#run-result), [Trace](#trace), [Trigger](#trigger).

### Trigger

A trigger decides when a recurring action is due. Its executor counts checks or remembers a previous clock reading. The algorithm decides when to check and what to do when the trigger fires. For example, a genetic algorithm can reevaluate its parents every tenth generation or when the environment changes.

See [Algorithm](#algorithm), [Clock](#clock), [Iteration](#iteration).

### Observation source

An observation source names a boundary of one configuration at which observations are captured: `Invocations` on an operator for its successful invocations, or `Iterations` and `Calls` on an algorithm for its yielded states and for call starts and outcomes. `ObservationSource<TObservation>` represents it. `ObservationSource.Create` creates the source of an operation of your own, of an algorithm boundary that your own observation record names, and of a consumer-defined role.

Creating a source installs nothing. An analyzer places the wrapper that captures its observations, and `Observing` forwards them to a callback without collecting a result.

See [Analyzer](#analyzer), [Observation](#observation), [Substitution](#substitution), [Trace](#trace).

### Experiment

An experiment is an ordered list of parameter grids with repetitions and a random stream setting. Creating an experiment run pairs every parameter candidate with each supplied problem and repetition.

See [Experiment trial](#experiment-trial), [Parameter candidate](#parameter-candidate), [Parameter grid](#parameter-grid), [Problem](#problem), [Run](#run).

### Parameter grid

A parameter grid (`ParameterGrid`) is an algorithm prototype and its ordered dimensions. Each combination of dimension values yields a parameter candidate. A grid with no dimensions yields its prototype once.

See [Algorithm](#algorithm), [Experiment](#experiment), [Parameter](#parameter), [Parameter candidate](#parameter-candidate).

### Parameter candidate

A parameter candidate is one algorithm configuration generated from a parameter grid. The experiment numbers parameter candidates in grid order, and equal configurations can have different numbers.

See [Experiment](#experiment), [Experiment trial](#experiment-trial), [Parameter](#parameter), [Parameter grid](#parameter-grid).

### Experiment trial

An experiment trial is one run of a parameter candidate on a problem for a particular repetition. Each trial has its own algorithm run, resolution scope and random generator.

See [Experiment](#experiment), [Parameter candidate](#parameter-candidate), [Problem](#problem), [Run](#run).

## Authoring

### Operation

An operation is a named action an operator performs, such as mutation or evaluation. Its executor interface defines the inputs and result of that action.

An operation is distinct from the executor that performs it: one executor can support several operations. Use operation for the action, executor for the callable runtime object, and invocation for one actual call of an operation, whatever the batch size.

Related terms:

- `Call`, `operation call`: `Alias`. Plain prose may say call. Names say invocation.

See [Executor](#executor), [Invocation wrapper](#invocation-wrapper), [Operator](#operator), [Operator roles](#operator-roles).

### Single-candidate operator

A single-candidate operator is a regular operator whose public role operation remains batch-wise. It can be used anywhere an ordinary operator of that role is expected and does not introduce a separate single-candidate execution contract.

The term describes an authoring pattern: the operator author implements the role logic for one candidate, and the single-candidate operator applies that logic independently across a batch of candidates and handles the batching. Use a role-specific form such as single-candidate mutator when the operator role matters.

See [Candidate](#candidate), [Operator](#operator), [Operator roles](#operator-roles).

### Child operator

A child operator is an operator configuration directly referenced by another configuration.

Child describes one immediate edge in the configuration graph. The same child operator may be referenced by multiple configurations, so the term does not imply exclusive ownership or a tree structure. Use a role-specific form such as child mutator when the operator role matters. Use nested operator only when referring more generally to an operator at any depth below another configuration.

See [Configuration graph](#configuration-graph), [Operator](#operator).

### Invocation wrapper

An invocation wrapper adds behavior, such as retrying, timing, counting or choosing a child, around each call an executor receives for one operation. It decides whether, how often and on which executor or random number generator the call proceeds.

A configured operator wrapper is a configuration that declares its child. When resolved, it installs an `IInvocationWrapper` around the resolved operation's executor. The configuration states the order of a chain of wrappers: a wrapper written inside another is closer to the executor, and a substitution applied later sits closer to the node it matches. Unlike an observation, a wrapper may change the behavior of the call.

See [Executor](#executor), [Observation](#observation), [Operation](#operation), [Substitution](#substitution).

### Observation

An observation is a read-only capture at a defined algorithm or operator boundary, or at the boundary of a consumer-defined role. What it carries depends on the boundary.

An observation may record data, but it must not change the observed operation's inputs, outputs, or internal computation. Explicit policies may later read observation data to make decisions, such as stopping a run after a budget is consumed.

See [analysis of algorithm runs](/guide/execution/observability-and-analysis) for what each boundary reports.

See [Analyzer](#analyzer), [Invocation wrapper](#invocation-wrapper), [Observation source](#observation-source).

## Domain vocabulary

### Representation

A representation is the scheme used to express domain-facing solutions as candidates.

In HeuristicLib, a representation is usually reflected by the candidate type and the way a problem interprets candidates. It is not normally a separate object. Do not use representation as a synonym for search space: the search space defines which candidate values are valid for a problem, while the representation describes how candidate values represent possible solutions.

Related terms:

- `Encoding`: `Alias`. Common in evolutionary-algorithm literature.
- `Genotype`: related evolutionary-algorithm term for the encoded candidate, which a decoder maps to a candidate of the problem.

See [Candidate](#candidate), [Decoder](#decoder), [Problem](#problem), [Search space](#search-space).

### Decoder

A decoder maps genotypes, the values an algorithm searches, to candidates of a problem. It lets an algorithm search another representation than the problem's.

A decoder also derives the search space of the genotypes from the search space of the problem. It is not an operator. The decoded problem calls it, so the algorithm and its variation and selection operators see only genotypes.

Related terms:

- `Decoded problem`: the problem over genotypes that a decoder and a problem form. Evaluating a genotype decodes it and evaluates the resulting candidate on the original problem.
- `Genotype`: a candidate of the decoded problem. Use it to tell the searched value from the candidate it decodes to.

See [Searching another representation](/reference/candidate-model#searching-another-representation) for examples.

See [Candidate](#candidate), [Problem](#problem), [Representation](#representation), [Search space](#search-space).

### Problem instance

A problem instance is the concrete domain data or parameterization for a problem when that part is useful to discuss separately.

Do not use problem instance to mean an ordinary programming-language object instance of a problem class.

See [Problem](#problem).

### Array shape

An array shape lists the dimensions of an array, such as `[12, 8]` for a matrix with twelve rows and eight columns. No dimension has a special meaning. The number of dimensions is the rank. The shape `[]` belongs to a scalar, a single element. It differs from `[1]`, a vector with one element.

`NDArray<T>` is an array of any shape. It stores data of any element type and has no arithmetic. `RealMatrix` is a matrix for linear algebra. `RealVector`, `IntegerVector` and `BoolVector` are vectors with arithmetic that also serve as candidates. None of them is a kind of `NDArray<T>`.

Related terms:

- `Value shape`: the array shape of the value that a column holds in one row, without the number of rows. A column with 100 rows and the value shape `[64]` stores an array of shape `[100, 64]`. A column with the value shape `[]` is called scalar.

See [Data and machine learning](/guide/domains/data-and-machine-learning#store-a-vector-or-matrix-per-row).

### Category

A category is one of the names that a column can have in its rows, such as `lathe` in the column `machine`. Such a column is a category column, and `CategoricalSeries` holds it. Categories have no order and no number to calculate with. The code of a category is only its position in the list of the column.

A parameter by category has one number for each category of a column. `Parameter(by: column)` writes it.

Do not say factor, level or class for these concepts.

See [Data and machine learning](/guide/domains/data-and-machine-learning#store-categories).

### Data schema

A data schema lists the columns of a table with their names, element types and value shapes, but without values or the number of rows. It describes what a table contains or what a model needs. Compiling a symbolic expression for a schema determines the element type and the shape of its result. A table matches a schema if it has every listed column with the same element type and value shape, and no unknown category. More columns and another order are allowed.

`DataSchema` holds one `ColumnSchema` for each column.

Related terms:

- `Element type`: the type of a single element of a column, also when each row holds several. `DType` lists the possible element types, such as `Float64` for `double`.

See [Data and machine learning](/guide/domains/data-and-machine-learning#check-that-a-table-fits).

### Expression grammar

An expression grammar describes all allowed expressions by the patterns from which they can be written. `ExpressionGrammar` holds it, and a search space can require it. An expression belongs to the grammar if its start can become this expression by replacing nonterminals with their patterns.

Related terms:

- `Nonterminal`: names one kind of part, such as an input or a whole model. It stands in a pattern for any part of this kind.
- `Production`: gives a nonterminal one pattern and a weight. The weight only influences random choices.

See [Restrict the structure](/guide/domains/symbolic-regression#restrict-the-structure), [Expression rule](#expression-rule).

### Expression placement

An expression placement is a place in an expression, or that of a whole new expression, together with everything that restricts what may stand there: the remaining length and depth, the types, the grammar, the rules and the symbols of the search space. `ExpressionPlacement` checks and performs a replacement at this place. Operators use one during a single call.

Related terms:

- `Expression tree builder`: builds a new part for a placement step by step. `ExpressionTreeBuilder` offers only symbols with which the part can still be completed.
- `Subtree creator`: decides how to build such a part. `ISubtreeCreator` is not an operator role of its own. An operator such as `SubtreeMutator` uses it, and most [creators](#creator) of expression trees are subtree creators too.

See [Write your own creator or mutator](/guide/domains/symbolic-regression#write-your-own-creator-or-mutator).

### Expression rule

An expression rule forbids or requires one thing in an expression, such as a logarithm of anything but an input. `ExpressionRule` is the base of the built-in rules and of those that users write. All rules of a search space must hold, besides its [grammar](#expression-grammar).

Related terms:

- `Expression selector`: selects the occurrences for which a rule applies, such as all variables. `ExpressionSelector` has the methods that create the rules. It is unrelated to a [selector](#selector), which selects candidates.
- `Point selection`: decides which place in an expression an operator changes. `PointSelection` only chooses among allowed places.

See [Restrict the structure](/guide/domains/symbolic-regression#restrict-the-structure), [Prefer some places](/guide/domains/symbolic-regression#prefer-some-places).

### External function

An external function is a function of symbolic expressions whose values a C# method calculates. `Symbols.Function` creates it. The library knows neither its formula nor its derivative, so the author states the derivative if a fit needs it. A function that `Symbols.Define` composes from other symbols is not external.

Related terms:

- `Shape rule`: the array shapes that an external function takes and returns for one row. `ArrayShapeRule` states them with fixed lengths and with names for lengths that must be equal.

See [Use a C# method](/guide/domains/symbolic-expressions#use-a-c-method), [Array shape](#array-shape).

## Status labels

Glossary entries may identify related terms by status:

- `Canonical`: the preferred project term.
- `Alias`: an accepted alternate term that may be useful in prose.
- `Avoid`: a term that should not be used for this concept, usually because it has a different meaning or creates ambiguity.
- `Provisional`: a current term or candidate term that may change after further design discussion.
