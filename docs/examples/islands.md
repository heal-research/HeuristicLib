# Search on several islands

An island genetic algorithm evolves several populations side by side (Tanese, 1989). They exchange a few good candidates from time to time. Between two migrations, each island can settle in a different region of the search space.

Start with a [console project](/guide/getting-started#create-the-project) and replace `Program.cs` with these blocks.

<ExampleFile name="Program.cs">

<<< ../../test/HeuristicLib.Tests.Docs/Fundamentals/IslandDocumentationSpecs.cs#island-imports{csharp}

```csharp
var cancellationToken = CancellationToken.None;
```

<<< ../../test/HeuristicLib.Tests.Docs/Fundamentals/IslandDocumentationSpecs.cs#island-run{csharp}

Each island evolves like a [genetic algorithm](/guide/algorithms/genetic-algorithm) with 50 candidates. In generations 20, 40, 60 and so on, it sends copies of its best five to the next island. A resident gives up its place only to a better immigrant.

`Population` holds the candidates of all islands, so ordinary traces and terminators follow the whole search. Read `Islands` to follow each island.

<<< ../../test/HeuristicLib.Tests.Docs/Fundamentals/IslandDocumentationSpecs.cs#island-observe{csharp}

</ExampleFile>

Compare generations 19 and 20 in the output. After the migration, each island is at least as good as the one before it was in generation 19.

- `NumberOfIslands` and `IslandSize` set the population. Five islands of 50 cost about 250 evaluations per generation. Migration evaluates nothing.
- `MigrationInterval` is the number of generations between two migrations. A short interval makes the islands alike sooner.
- `Migrants` takes a count or a share of `IslandSize`, rounded up. Every receiving island gets that many from each of its sources.
- `Topology` names the sources. `MigrationTopology.Ring` is the default. With `MigrationTopology.FullyConnected`, each island receives candidates from all others. Derive a record from `MigrationTopology` for a topology of your own. A topology is a configuration of its own: [declare its settings](/extend/declaring-parameters) if it has any, and [give it an identifier](/extend/configuration) to save it in documents.
- `EmigrantSelector` chooses who migrates, and `ImmigrantReplacer` chooses who stays. To let every immigrant replace one of the worst residents, use `new ElitismReplacer<RealVector>(elites: 45)` here. The 45 is the island size minus the five immigrants from one source. With another topology, subtract the immigrants from all sources.
- The islands share all operators. Each operator is called for one island at a time. The terminator and interceptor see the whole state once per generation, after the migration.

To continue a run, pass its last state as `initialState`. The migration schedule goes on from there.

## References

- Tanese, R. (1989). Distributed genetic algorithms. Proceedings of the Third International Conference on Genetic Algorithms, 434–439.
