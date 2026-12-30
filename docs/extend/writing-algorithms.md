# Writing algorithms

Build a search loop that yields one evaluated candidate at each step. If you only need to change a score or a move, start with a [problem](/guide/fundamentals/problems) or an [operator](/extend/writing-operators).

## Configuration and execution

An algorithm has two parts:

1. An immutable configuration record that holds operators and settings.
2. An executor bound to resolved operators and the interceptor, with private fields and references to any run-bound results it uses.

Each call to `RunStreaming` or `RunToCompletionAsync` starts an independent root execution. A scope keeps one executor per configuration and problem. [Configurations](/guide/fundamentals/configurations#sharing-executors) explains when a child scope builds its own and how `Sharing` keeps one.

For custom streaming control flow, derive the executor from `AlgorithmExecutor<TSearchState>` and write it as a private nested `Executor` class. Keep the search space or problem in the executor constructor when it reads that contract. A wrapper can use `WrappingAlgorithmExecutor<TSearchState>` to retain its resolved `ChildAlgorithm`.

## Implement an iterative algorithm

Derive from `IterativeAlgorithm` when one previous state produces one next state. This example creates and evaluates one candidate per step:

<ConceptFlow :steps="[['Create', 'Request one candidate'], ['Evaluate', 'Score a batch of one'], ['Return', 'Pair candidate and score in a state']]">

This step can ignore the previous state. A hill climber would use it to decide whether to keep the new candidate.

</ConceptFlow>

<<< ../../test/HeuristicLib.Tests.Docs/Extending/AlgorithmAuthoringDocumentationSpecs.cs#iterative-algorithm-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Extending/AlgorithmAuthoringDocumentationSpecs.cs#iterative-algorithm-type{csharp}

### Why the configuration declares its properties

Validation and substitution reach a child only through its declared parameter. An undeclared child is not checked and cannot be replaced. `[Parameter]` generates a declaration for the marked property, here `CreatorParameter` and `EvaluatorParameter`, and adds both to the inherited parameters that `GetParameters()` returns. Every configuration with settings or children needs these declarations. [Declaring parameters](/extend/declaring-parameters) shows the generated code, the package it needs and when to write the declarations by hand.

### Why the configuration names only the candidate

`SingleCreateAlgorithm` never reads a member of a particular problem. It binds its operators through the supplied scope, so it does not need to name either, and the base above takes three type arguments: the algorithm's own type, the candidate, and the state it produces.

Operator slots, including terminators, name their operation and candidate. An interceptor slot also names the search state its operation returns, as the inherited `IOperator<Interception<SingleSolutionState<RealVector>>, RealVector>? Interceptor` does. `IOperator<Creation, RealVector>` accepts any creator written for real vectors, including one written against `BoundedRealVectorSearchSpace`, because the run supplies the space when the executor is created.

The run's search space and problem arrive as method type arguments on `CreateExecutor`, together with a scope typed to them whose `Problem` property supplies the object. The nested executor only needs the resolved operators and interceptor. Configurations omit the run types from operator slots.

Resolution calls this protected hook for every build. The hook returns `IterativeAlgorithmExecutor`, so the compiler requires an executor that applies the interceptor. Resolve the optional `Interceptor` alongside the other configured children and pass it to the executor constructor. The executor base applies it in the iteration loop, before checking terminal state and yielding. Its result becomes the next iteration's previous state. `ExecuteStep`, the interceptor and the protected `IsTerminalState` hook each receive their own random number generator for the iteration. An algorithm that owns a terminator passes it the generator that `IsTerminalState` receives.

For a recurring decision such as reevaluation, resolve each independently used trigger in a child scope when constructing the executor. For example, use `Reevaluation is null ? null : scope.CreateChildScope().Resolve(Reevaluation)`. Resolving two uses of the same trigger in one scope shares their counter or previous clock reading. Check `IsDue()` once per step that consumes an existing state, before using its scores. Initialization does not count.

### When to name the search space and problem instead

An algorithm that reads something only one problem has, such as a distance matrix or a dataset, derives from the five-argument base. This algorithm always visits the nearest remaining city. It passes the problem to its executor, which reads the distances and is left out here:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/AlgorithmAuthoringDocumentationSpecs.cs#problem-specific-algorithm{csharp}

Here `CreateExecutor` takes no method type arguments, because the scope is typed to the declared search space and problem. Operator slots still omit the run types. A run with another search space or problem is refused before the hook is called.

Use `.TerminatedAfterIterations(count)` or another terminator when the algorithm does not stop itself.

## Bind children and keep state

Resolve the optional interceptor and every other configured child operator through the scope that `CreateExecutor` receives. Retain the resolved children on the executor. Do not call operator configurations directly from `ExecuteStep` or resolve children on every iteration.

Keep private counters and adaptation data in executor fields. An executor that should outlive a child scope, such as a cache, is kept by sharing its configuration: [Sharing executors](/guide/fundamentals/configurations#sharing-executors) states who owns it and which scopes reuse it, and [Evaluations of a refined candidate](/guide/fundamentals/operator-composition#evaluations-of-a-refined-candidate) shows it for a cache. Resolve a counter or duration with `scope.Resolve(counter)`, and use `scope.Results.Result(analyzer)` for an analysis result. Keep iteration position, previous search state and invocation local values in the operation or iterator. A paused iterator retains its children, interceptor and run-bound results when another context constructs an executor. Never mutate the configuration record.

## Give every operator call its own generator {#random-streams}

An algorithm never passes one generator to two operator calls. Operators fork the generator they receive, so two calls with the same generator draw the same numbers. A crossover and a mutator would then make related choices for every offspring. [When to fork](/guide/execution/randomness#when-to-fork) explains why drawing in between does not separate them.

Fork the step's generator by the name of the operator, as the example does with `nameof(Creator)` and `nameof(Evaluator)`. When a step calls an operator more than once, fork again by the index of the call:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/AlgorithmAuthoringDocumentationSpecs.cs#fork-repeated-calls{csharp}

Keep the keys fixed. Renaming an operator property changes the results of seeded runs. A key that depends on thread IDs or completion order makes runs irreproducible. Runs of child algorithms and evaluations of a problem count as calls too. The `HLib0008` analyzer reports a generator that one method passes to several of these calls.

## Search through neighbors

A local search declares an `IOperator<Exploration, TCandidate>` when it goes through neighbors and an `IOperator<Mutation, TCandidate>` when it draws one at a time. Resolved, they return batches from `Explore(current, batchSize, random)` and `DrawNeighbors(current, count, random)`. Pass each batch to the evaluator:

- `evaluator.Examine(neighbors, current, random, problem)` gives the quality of every neighbor, from scores when the problem has them. `Confirm(index)` returns one neighbor with its full evaluation and fails when the score contradicts it. It returns null when a limit of evaluations has nothing left for it, and then the search stays where it is. Publish only confirmed neighbors.
- `Accept(index)` returns the neighbor with its score, without a full evaluation. It is for a search that moves many times between two published states, such as simulated annealing.
- `Examine` leaves out neighbors that a limit of evaluations has nothing left for. `examined.Neighbors` can therefore be shorter than the batch, or empty. A search that does not end by itself ends when it is empty, because a limit can stop one evaluation below the budget that would end the run.
- `evaluator.EvaluateWithinLimit([candidate], random)` evaluates any other solution of a step, such as a shaken one. When a limit is used up it returns nothing, while `Evaluate` returns a fallback that looks like a quality.
- `evaluator.FindImprovement(...)` is one complete step of a descent.
- `evaluator.TryScore(neighbors, quality, random)` only asks for scores and returns null when there are none.

`HillClimber` uses nothing else. A search that remembers moves, such as tabu search, reads them with `neighbors.GetMove(index)`.

An algorithm that runs another local search inside, such as an iterated local search, must expect a call without any state: a climber that starts in a local optimum publishes nothing. Keep the start then, with `await localSearch.RunStreamingAsync(random, start, cancellationToken).LastOrDefaultAsync(cancellationToken) ?? start`. Give both the same evaluator, because the inner search scores from the quality of the start.

## An objective that changes during a run

A problem's objective is fixed for the lifetime of the problem object, and a selector or replacer reads it from the problem it is bound to. An algorithm whose ranking changes while it runs does not pass that objective to a selector or a replacer. MOEA/D (Zhang and Li, 2007), for example, compares under a scalarization whose ideal point can move after every evaluation. That ranking is the algorithm's own value strategy over objective vectors: an immutable value that holds what is configured, such as the weights of the scalarization, while what changes, such as the ideal point, is executor state. MOEA/D is not in the library, so this sketch shows only the pattern:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/VaryingObjectiveDocumentationSpecs.cs#varying-objective-imports{csharp}

<<< ../../test/HeuristicLib.Tests.Docs/Extending/VaryingObjectiveDocumentationSpecs.cs#varying-objective-strategy{csharp}

The static selection helpers take an objective for this case. `TournamentSelector.Select(population, objective, count, random, tournamentSize)` ranks under the `ObjectiveDirections` it is given, so the executor builds one from its current state whenever it selects. The example's inputs are a scalarization with two weights, an ideal point over two objectives, a random number generator and a neighbourhood of two evaluated candidates, `a` and `b`:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/VaryingObjectiveDocumentationSpecs.cs#varying-objective-inputs{csharp}

The helper then ranks under the scalarization of whatever the ideal point is at the call:

<<< ../../test/HeuristicLib.Tests.Docs/Extending/VaryingObjectiveDocumentationSpecs.cs#varying-objective-usage{csharp}

In the example `b` wins while the ideal point sits where the two candidates put it, and `a` wins once an evaluation has moved the ideal point. The operators the algorithm resolves through its scope keep ranking under the problem's objective. To give an operator another fixed objective instead, [resolve it under a problem with that objective](/extend/writing-operators#resolve-an-operator-under-another-objective).

## Recommend operators

Recommendation discovery uses `IRecommends<TOperator>`, where `TOperator` is the requested operator role. `TryCreateRecommendedOperator` returns `true` with a fresh, nonnull operator. It returns `false` with `null` when the source declines for its current state. A problem or search space can implement this contract for built in or consumer defined roles. Consumer algorithms can use `OperatorRecommendationResolution` to apply the same precedence. Its `GetOrRecommend` fills one parameter, and `ThrowIfIncomplete` reports every parameter left unresolved in one exception. `GetOrRecommendOptional` returns null instead of reporting a parameter. Use it only for an operator that saves time and leaves the search as it is. [Use operator recommendations](/guide/fundamentals/algorithms#use-operator-recommendations) describes the precedence from the user's side.

## Preserve run behavior

A custom algorithm should:

1. Yield a state after each meaningful step.
2. Accept the supplied random source and fork it under a stable key for [every operator call](#random-streams).
3. Check cancellation through the inherited run loop. Operators receive the run's token on their own. A long computation inside a step checks `scope.CancellationToken`.
4. Keep simultaneous runs independent.
5. Work with interceptors when it derives from `IterativeAlgorithm`.

Read [Algorithm runs](/guide/execution/running-algorithms) for the consumer model and [Execution nodes](/contributing/architecture/execution-nodes) for the internal ownership rules.

To write an algorithm that coordinates other algorithms rather than operators, continue with [Write a meta-algorithm](/extend/writing-meta-algorithms).

## References

- Zhang, Q. and Li, H. (2007). [MOEA/D: A multiobjective evolutionary algorithm based on decomposition](https://doi.org/10.1109/TEVC.2007.892759). IEEE Transactions on Evolutionary Computation 11(6), 712–731.
