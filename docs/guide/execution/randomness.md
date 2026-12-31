# Reproducible randomness

Record a seed so you can replay a run. A run forks the generator it receives and does not advance it, so a second run with the same generator on the same computer repeats the first one exactly, unless the run has a time limit or its evaluation is nondeterministic. [Fork the generator for each run](#repeated-runs) to get different results.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RandomnessDocumentationSpecs.cs#randomness-seeded-run{csharp}

Save the seed, configuration, engine, package version and problem data. Neighboring seeds work for independent trials with the default and Philox profiles. See [System profile limitations](#choose-an-engine).

On another processor or operating system, or with another version of .NET, last digits can differ, for example because the order of the additions depends on the width of the vector instructions. A close decision can then send a seeded search down another path.

For repeated trials, use [experiments](/guide/execution/experiments#repeat-a-configuration). For independent work within a trial, [fork the stream](#fork-independent-streams) by the identity of the work.

## Draw values

Methods such as `NextDouble()` and `NextInt(10)` advance the generator. Changing the order or number of calls changes every value that follows.

`NextDouble()` samples `[0, 1)`. `NextUInt64()` draws 64 bits. Array and span extensions follow the same sequence as repeated scalar calls.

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

An engine produces the raw 64-bit draws, and the generator derives every value from them the same way. `RandomNumberGenerator.Create(seed)` uses the PCG64-DXSM engine, a member of the PCG family (O'Neill, 2014). Pass `RandomProfile.Philox` or `RandomProfile.System` as a second argument to select a different engine. Philox is the counter-based engine of Salmon et al. (2011). The engines and the interfaces for a profile of your own are in `HEAL.HeuristicLib.Random`.

`RandomProfile.System` derives a 32-bit seed from the seed and fork keys. `System.Random` treats opposite seeds alike, so streams can collide. HeuristicLib takes the top 53 bits of eight `NextBytes` bytes, producing different doubles from `System.Random.NextDouble()`.

Record the profile alongside the seed and HeuristicLib version. To replay a System-profile run from a version that called `System.Random.NextDouble()` directly, use the original package version.

## Fork independent streams

`Fork(ulong forkKey)` derives a child generator without drawing a value or changing the parent:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RandomnessDocumentationSpecs.cs#randomness-nested-forks{csharp}

The same parent and fork key always produce the same child stream:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RandomnessDocumentationSpecs.cs#randomness-fork{csharp}

```
root.Fork(0) first draw: 0.7457
root.Fork(1) first draw: 0.9445
root.Fork(0) again:      0.7457
```

Forking leaves the parent unchanged. Repeating a key reproduces its stream regardless of call order. Different keys yield unrelated streams with the default and Philox profiles.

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

NumPy hashes seeds differently and `spawn()` counts existing children. `Fork` uses an explicit key, needs no counter and supports concurrent calls.

## When to fork

| Situation                                                                                         | What to do                                                           |
| ------------------------------------------------------------------------------------------------- | -------------------------------------------------------------------- |
| Work that may run in parallel, such as the items of a batch or the trials of an experiment        | Fork once per item, keyed by its index                               |
| An algorithm or composition that calls several operators, child algorithms or problem evaluations | Fork once per call, even when the calls always run one after another |
| Sequential code inside one operator, such as a loop over genes or tournaments                     | Keep drawing from the same generator                                 |
| A wrapper that makes a single child call                                                          | Pass the generator on                                                |

Fork once per operator call. Reusing the generator repeats the operator’s child forks even if you draw from it between calls.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RandomnessDocumentationSpecs.cs#randomness-operator-forks{csharp}

Separate streams also keep a change local. A crossover that draws more numbers than another one does not shift the numbers of the mutator after it:

<StreamIsolation>

The numbers a mutator draws after two different crossovers. With one generator for both calls, the crossover decides which numbers are left for the mutator. With a fork per call, the mutator draws the same numbers after either crossover.

</StreamIsolation>

Identical mutation draws can act on different offspring. Compare crossovers over [multiple trials](./experiments#repeat-a-configuration).

## Streams that algorithms pass to operators

Iterative algorithms fork by iteration index, then separately for the step, interceptor and internal terminator.

<ForkTree>

Streams derived from one root seed. A loop over runs forks the root once per run. Inside a run, the algorithm forks one stream per iteration and splits it into separate streams for the operators, the interceptor and the terminator.

</ForkTree>

The step forks its stream again for each operator call, keyed by the name of the operator property such as `Selector`, `Crossover` or `Mutator`. Operators that treat each item independently fork once more, keyed by the item's position in the batch:

<OperatorStreams>

The streams inside one iteration of a genetic algorithm. Each strip is one random stream and its shades stand for the numbers drawn. No two strips are the same.

</OperatorStreams>

A crossover child’s stream depends on seed, iteration, `Crossover` and position. For partial mutation, the algorithm draws which children to mutate before forking for their batch.

`TerminatedBy` forks from the run under `Terminator`, then per yielded state. Moving a random terminator between placements changes its draws but leaves algorithm streams alone. Repeated `TerminatedBy` calls share keys. Use `AnyTerminator` for separate streams. Built-in terminators draw nothing.

## Parallel work

Give each independent unit of work its own child generator. Results then stay stable when the degree of parallelism changes:

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RandomnessDocumentationSpecs.cs#randomness-parallel-forks{csharp}

Sharing one generator across concurrent workers makes results depend on draw order. Fork before starting parallel work.

## Repeated runs

Algorithms do not own a seed. Derive one generator per run. Passing `rootRandom` itself to every run would produce the same result 20 times.

<<< ../../../test/HeuristicLib.Tests.Docs/Execution/RandomnessDocumentationSpecs.cs#randomness-repeated-runs{csharp}

The [experiments API](/guide/execution/experiments#compare-problems-and-control-random-streams) assigns random streams by problem and repetition. An experiment can also fork an independent starting stream for each parameter candidate.

## Rules to keep

- Create the root generator at the application or experiment boundary.
- Pass generators into algorithms and operators.
- Use `Next...` methods to draw values.
- Use `Fork` with stable keys for independent work.
- Fork a generator for every operator call instead of passing one generator to two calls.
- Record the root seed with every reported result.

## Next steps

- [Compare runs](./experiments) shows how to repeat a search across independent trials.
- [Algorithm runs](/guide/execution/running-algorithms) covers run creation and cancellation.

## References

- O'Neill, M. E. (2014). [PCG: A family of simple fast space-efficient statistically good algorithms for random number generation](https://www.cs.hmc.edu/tr/hmc-cs-2014-0905.pdf). Technical report HMC-CS-2014-0905, Harvey Mudd College.
- Salmon, J. K., Moraes, M. A., Dror, R. O. and Shaw, D. E. (2011). [Parallel random numbers: As easy as 1, 2, 3](https://doi.org/10.1145/2063384.2063405). Proceedings of the 2011 International Conference for High Performance Computing, Networking, Storage and Analysis, article 16.
