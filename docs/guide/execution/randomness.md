# Reproducible randomness

Every HeuristicLib run receives an `IRandomNumberGenerator`. Create it from a recorded seed:

```csharp
var random = RandomNumberGenerator.Create(seed: 123);
var finalState = await algorithm.RunToCompletionAsync(problem, random);
```

Keep the seed with the algorithm configuration, package version and problem data. The same inputs reproduce the same random sequence.

Floating-point results can still differ in their last digits between processors, because the library computes with the widest vector instructions a processor offers. A search whose decisions hinge on such digits, such as symbolic regression with fitted constants, can then take another path on another machine. On one machine, the same inputs reproduce the same run.

## Draw values

Methods such as `NextDouble()` and `NextInt(10)` advance the generator. Changing the order or number of calls changes every value that follows.

The generator offers two basic draws: `NextDouble()` for a value in `[0, 1)` and `NextUInt64()` for 64 random bits. Ranged values, other value types, arrays and span fills are extension methods built on `NextDouble()`. Their array and span forms draw exactly like repeated single calls.

Use the provided sampling helpers instead of implementing common distributions yourself:

```csharp
double unitValue = random.NextDouble();
double boundedValue = random.NextDouble(-5.0, 5.0);
double normalValue = random.NextNormal(mu: 0.0, sigma: 1.0);
RealVector candidate = random.NextRealVectorUniform(searchSpace);
```

With `RandomNumberGenerator.Create(seed: 123)` and a four dimensional Rastrigin search space, those four calls produce:

```
unitValue     0.2107
boundedValue  1.7587
normalValue   -0.3852
candidate     [-2.896, -3.298, 1.059, -4.884]
```

Creators such as `UniformDistributedCreator` and `RandomPermutationCreator` use the same random source when an algorithm creates candidates.

## Choose an engine

An engine produces the raw 64-bit draws, and the generator derives every value from them the same way. `RandomNumberGenerator.Create(seed)` uses the PCG64-DXSM engine. Pass `RandomProfile.Philox` or `RandomProfile.System` as a second argument to use the Philox engine or .NET's `System.Random`. The seed and the profile together determine the random sequence.

## Fork independent streams

`Fork(ulong forkKey)` derives a child generator without drawing a value or changing the parent:

```csharp
var trialRandom = random.Fork(trialIndex);
var candidateRandom = trialRandom.Fork(candidateIndex);
```

The same parent and fork key always produce the same child stream:

```csharp
var root = RandomNumberGenerator.Create(seed: 123);

Console.WriteLine($"root.Fork(0) first draw: {root.Fork(0).NextDouble():F4}");
Console.WriteLine($"root.Fork(1) first draw: {root.Fork(1).NextDouble():F4}");
Console.WriteLine($"root.Fork(0) again:      {root.Fork(0).NextDouble():F4}");
```

```
root.Fork(0) first draw: 0.7379
root.Fork(1) first draw: 0.3664
root.Fork(0) again:      0.7379
```

Different keys give unrelated streams, and the same key gives the same stream every time. Note that the third line repeats the first even though a fork happened in between: forking does not advance the parent, so the order in which you fork does not matter.

Use stable keys such as a trial index, iteration number, operator index or candidate index.

Do not derive fork keys from task completion order, thread IDs or timestamps. Those values change when scheduling changes.

## Streams that algorithms pass to operators

Iterative algorithms fork the run's generator once per iteration, keyed by the iteration index, and pass that fork to the step's operators, the interceptor and their own terminator. A terminator added with `TerminatedBy` receives a separate stream, forked from the run's generator under a dedicated key and then once per yielded state. In both placements a terminator that draws leaves the algorithm's random sequence unchanged.

<ForkTree>

Streams derived from one root seed. A loop over runs forks the root once per run. Inside a run, the algorithm forks one stream per iteration and passes it to that iteration's step.

</ForkTree>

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
- Record the root seed with every reported result.

## Next steps

- [Analysis of algorithm runs](/guide/execution/observability-and-analysis) continues the guide with what a run records.
- [Algorithm runs](/guide/execution/running-algorithms) covers run creation and cancellation.
