# Reproducible randomness

Record a seed so you can replay a run. Create a fresh generator with that seed each time. Reusing the same generator object continues from its current position.

```csharp
var random = RandomNumberGenerator.Create(seed: 123);
var finalState = await algorithm.RunToCompletionAsync(problem, random);
```

Keep the seed with the algorithm configuration, engine, package version and problem data. The same inputs reproduce the same random sequence. Any seeds will do for repeated runs: neighboring seeds such as 1 and 2 give unrelated streams. The System profile is an exception, see [Choose an engine](#choose-an-engine).

Floating-point results can still differ in their last digits between processors, because the library computes with the widest vector instructions a processor offers. A search whose decisions hinge on such digits, such as symbolic regression with fitted constants, can then take another path on another machine. On one machine, the same inputs reproduce the same run.

For repeated trials, use [experiments](/guide/execution/experiments#repeat-a-configuration). For independent work within a trial, [fork the stream](#fork-independent-streams) by the identity of the work.

## Draw values

Methods such as `NextDouble()` and `NextInt(10)` advance the generator. Changing the order or number of calls changes every value that follows.

The generator offers two basic draws: `NextDouble()` for a value in `[0, 1)` and `NextUInt64()` for 64 random bits. Ranged values, other value types, arrays and span fills are extension methods built on `NextDouble()`. Their array and span forms draw exactly like repeated single calls.

Use the provided sampling helpers instead of implementing common distributions yourself:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RandomnessDocumentationSpecs.cs#randomness-draw-values{csharp}

With `RandomNumberGenerator.Create(seed: 123)` and a four dimensional Rastrigin search space, those four calls produce:

```
unitValue     0.7379
boundedValue  -3.7356
normalValue   0.4263
candidate     [-0.958, -2.989, -2.640, -2.737]
```

Creators such as `UniformDistributedCreator` and `RandomPermutationCreator` use the same random source when an algorithm creates candidates.

## Choose an engine

An engine produces the raw 64-bit draws, and the generator derives every value from them the same way. `RandomNumberGenerator.Create(seed)` uses the PCG64-DXSM engine. Pass `RandomProfile.Philox` or `RandomProfile.System` as a second argument to select a different engine.

`RandomProfile.System` fills eight bytes with `System.Random.NextBytes` for each raw draw. HeuristicLib uses the top 53 bits for `NextDouble()`, so its seeded doubles differ from those returned by `System.Random.NextDouble()`. The engine passes 32 bits derived from the seed and the fork keys to `System.Random`, which treats a seed and its negation alike. Different seeds or fork keys can therefore produce the same stream.

Record the profile alongside the seed and HeuristicLib version. To replay a System-profile run from a version that called `System.Random.NextDouble()` directly, use the original package version.

## Fork independent streams

`Fork(ulong forkKey)` derives a child generator without drawing a value or changing the parent:

```csharp
var trialRandom = random.Fork(trialIndex);
var candidateRandom = trialRandom.Fork(candidateIndex);
```

The same parent and fork key always produce the same child stream:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RandomnessDocumentationSpecs.cs#randomness-fork{csharp}

```
root.Fork(0) first draw: 0.7457
root.Fork(1) first draw: 0.9445
root.Fork(0) again:      0.7457
```

With the default and Philox profiles, different keys give unrelated streams, and with every profile the same key gives the same stream every time. Note that the third line repeats the first even though a fork happened in between: forking does not advance the parent, so the order in which you fork does not matter.

Use stable keys such as a trial index, iteration number, operator index or candidate index. The key can also be a name, which suits the operators of an algorithm:

```csharp
var crossoverRandom = random.Fork(nameof(Crossover));
```

A name selects the same stream in every process, on every runtime and on every platform. Names are case-sensitive. Renaming the operator property changes the stream and with it the results of seeded runs.

Do not derive fork keys from task completion order, thread IDs or timestamps. Those values change when scheduling changes.

### Compared with NumPy

`Fork` works like a NumPy `SeedSequence` whose spawn key you supply yourself. A chain of forks corresponds to a longer spawn key:

```python
def fork(seed, *keys):
    sequence = np.random.SeedSequence(seed, spawn_key=keys)
    return np.random.default_rng(sequence)

fork(123, 1, 17)  # like Create(seed: 123).Fork(1).Fork(17)
```

Only the principle is the same. The two libraries hash seeds differently, so the numbers differ. NumPy's `spawn()` picks the next key by counting the children it already created. `Fork` keeps no such counter. It is therefore safe to call from several threads, and the same key used twice gives the same stream twice.

## When to fork

| Situation                                                                                         | What to do                                                           |
| ------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------- |
| Work that may run in parallel, such as the items of a batch or the trials of an experiment        | Fork once per item, keyed by its index                               |
| An algorithm or composition that calls several operators, child algorithms or problem evaluations | Fork once per call, even when the calls always run one after another |
| Sequential code inside one operator, such as a loop over genes or tournaments                     | Keep drawing from the same generator                                 |
| A wrapper that makes a single child call                                                          | Pass the generator on                                                |

Never pass one generator to two operator calls. Operators fork the generator they receive, for example once per candidate. Two calls with the same generator fork the same keys and draw the same numbers. Drawing a value between the calls does not help, because a fork does not depend on earlier draws. Fork once per call instead:

```csharp
var children = crossover.Cross(parents, random.Fork(nameof(Crossover)));
var mutated = mutator.Mutate(children, random.Fork(nameof(Mutator)));
```

Separate streams also keep a change local. A crossover that draws more numbers than another one does not shift the numbers of the mutator after it:

<StreamIsolation>

The numbers a mutator draws after two different crossovers. With one generator for both calls, the crossover decides which numbers are left for the mutator. With a fork per call, the mutator draws the same numbers after either crossover.

</StreamIsolation>

This helps you trace and reproduce a run. It does not make a comparison of two crossovers more precise. The mutator draws the same numbers but receives other children, so the two runs drift apart within a few generations. Compare operators over many [repetitions](/guide/execution/experiments).

## Streams that algorithms pass to operators

The built-in algorithms give every operator call of a step its own random stream. An iterative algorithm forks the run's generator once per iteration, keyed by the iteration index. From that fork it derives one stream each for the step, the interceptor and its own terminator.

<ForkTree>

Streams derived from one root seed. A loop over runs forks the root once per run. Inside a run, the algorithm forks one stream per iteration and splits it into separate streams for the operators, the interceptor and the terminator.

</ForkTree>

The step forks its stream again for each operator call, keyed by the name of the operator property such as `Selector`, `Crossover` or `Mutator`. Operators that treat each item independently fork once more, keyed by the item's position in the batch:

<OperatorStreams>

The streams inside one iteration of a genetic algorithm. Each strip is one random stream and its shades stand for the numbers drawn. No two strips are the same.

</OperatorStreams>

Every stream therefore has an address made of fork keys. The numbers of one crossover child follow from the seed, the iteration, the name `Crossover` and the child's position. Nothing else that ran before affects them. When only some children mutate, the mutation stream first draws which ones and is forked once more for their batch.

A terminator added with `TerminatedBy` receives a stream forked from the run's generator under the name `Terminator` and then once per yielded state. In both placements a terminator that draws leaves the algorithm's random sequence unchanged. Several `TerminatedBy` calls on one algorithm use the same name, so terminators that draw would receive the same numbers. Combine such terminators in one `AnyTerminator`, which gives each its own stream.

The two placements give the same terminator different random numbers. A terminator that draws can therefore stop the same seeded run at a different state when it moves between an algorithm's `Terminator` setting and `TerminatedBy`. The built-in terminators draw nothing and behave identically in both placements.

## Parallel work

Give each independent unit of work its own child generator. Results then stay stable when the degree of parallelism changes:

```csharp
Parallel.For(0, candidates.Count, index =>
{
    var candidateRandom = random.Fork((ulong)index);
    Mutate(candidates[index], candidateRandom);
});
```

Sharing one generator across concurrent workers makes results depend on draw order. Fork before starting parallel work.

## Repeated runs

Algorithms do not own a seed. Derive one generator per run:

```csharp
var rootRandom = RandomNumberGenerator.Create(seed: 123);

for (ulong runIndex = 0; runIndex < 20; runIndex++)
{
    var runRandom = rootRandom.Fork(runIndex);
    var state = await algorithm.RunToCompletionAsync(problem, runRandom);
    Save(runIndex, state);
}
```

The [experiments API](/guide/execution/experiments#compare-problems-and-control-random-streams) assigns random streams by problem and repetition. An experiment can also fork an independent starting stream for each parameter candidate.

## Rules to keep

- Create the root generator at the application or experiment boundary.
- Pass generators into algorithms and operators.
- Use `Next...` methods to draw values.
- Use `Fork` with stable keys for independent work.
- Fork a generator for every operator call instead of passing one generator to two calls.
- Record the root seed with every reported result.

## Next steps

- [Analysis of algorithm runs](/guide/execution/observability-and-analysis) continues the guide with what a run records.
- [Algorithm runs](/guide/execution/running-algorithms) covers run creation and cancellation.
