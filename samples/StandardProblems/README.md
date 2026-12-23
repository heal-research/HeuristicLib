# Standard problems

An image with problems of HeuristicLib itself, for searches that need no code of their own. The program is one statement with [HeuristicLib.Worker](../../src/HeuristicLib.Worker/README.md).

```bash
dotnet publish samples/StandardProblems --os linux --arch x64 -c Release -t:PublishContainer
```

It offers the problem `test-function`. The data of a job selects the function, which is `ackley`, `griewank`, `rastrigin`, `rosenbrock` or `sphere`:

```json
{ "function": "rastrigin", "dimension": 10 }
```

The [server](../../src/HeuristicLib.Server/README.md) uses it in its first example.
