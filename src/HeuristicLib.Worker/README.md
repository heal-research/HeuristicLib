# HeuristicLib.Worker

Turn a program with your own problems, operators and candidate types into a container image that a [HeuristicLib server](https://github.com/heal-research/HeuristicLib/tree/main/src/HeuristicLib.Server) can run. The server never loads your code. It starts the image, asks what it can do and gives it jobs.

> [!WARNING]
> HeuristicLib is in alpha, and this package is new. Its API and its formats can change between prereleases. Pin the package version when repeatable builds matter, and use a server of the same version.

## Install

```console
dotnet new console --name ShiftPlanning
dotnet add ShiftPlanning package HEAL.HeuristicLib.Worker --prerelease
```

The package references `HEAL.HeuristicLib`.

## Write the program

The whole program is one statement, for example this one from the sample [ShiftPlanning](https://github.com/heal-research/HeuristicLib/tree/main/samples/ShiftPlanning):

```csharp
return await new WorkerProgram(typeof(ChangeShift).Assembly)
    .Offer("clinic", new ShiftPlanningProblem(clinic))
    .Offer("ward", data => new ShiftPlanningProblem(data), example: clinic)
    .RunAsync(args);
```

`WorkerProgram` finds the components in the assemblies that you name, and those of HeuristicLib. A component needs an [identifier](https://heuristiclib.github.io/extend/configuration.html) for this.

The first form of `Offer` takes a problem that brings its own data. The second creates the problem from data that comes with each job, so a new dataset needs no new image. Its example shows a client what to send.

## Try it without a server

The program has two commands:

| Command    | Input                               | Output                                                                                                            |
| ---------- | ----------------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| `describe` | None                                | One JSON document with the problems, their configuration and data schemas, their result tables and all components |
| `run`      | A job as JSON on the standard input | One JSON message per line: new rows of a table, a new best solution, and the outcome as the last line             |

```console
dotnet run --project ShiftPlanning -- describe
dotnet run --project ShiftPlanning -- run < job.json
```

A job names the problem, the [configuration](https://heuristiclib.github.io/reference/configuration-format.html) of the algorithm and the seed. The data and the time limit are optional:

```json
{"problem": "ward", "configuration": {"version": 1, "root": …}, "seed": 42, "data": {"nurses": 12, …}, "maximumSeconds": 60}
```

Text that a problem or an operator prints goes to the error output, so it cannot damage the messages.

## Publish the image

The .NET SDK builds the image. It needs no Dockerfile:

```console
dotnet publish ShiftPlanning --os linux --arch x64 -c Release -t:PublishContainer -p:ContainerRepository=shift-planning
```

This hands the image to the Docker engine of your computer. The [server](https://github.com/heal-research/HeuristicLib/tree/main/src/HeuristicLib.Server#offer-images) describes how to publish it to a registry and how to approve it.

## How it works with a server

A program that a server started exchanges the same data over HTTP. It calls the server and never the other way round, so the server does not have to reach the computer that runs the program. Two variables in its environment tell the program where to call:

| Variable                    | Value                                                   |
| --------------------------- | ------------------------------------------------------- |
| `HEURISTICLIB_SERVER_URL`   | The address of the one run or image that it works for   |
| `HEURISTICLIB_SERVER_TOKEN` | A bearer token that is valid for this run or image only |

| Command    | Request                            | Meaning                                                                             |
| ---------- | ---------------------------------- | ----------------------------------------------------------------------------------- |
| `describe` | `PUT description`                  | Sends the document that the command prints otherwise                                |
| `run`      | `POST attempts`                    | Begins to work on the run. The answer has the number of the attempt and the job     |
|            | `POST attempts/{attempt}/messages` | Sends the messages since the last request, with a number that counts these requests |

The status 410 tells the program that nobody needs it any more, and it ends. When the server is unreachable or a proxy answers in its place, the program repeats the request for up to an hour, and the search continues meanwhile. Each `POST attempts` carries a random key and each request with messages a number, so the server recognizes a repeated one.

## Results of long runs

The table `best-quality` has a row for each improvement. The table `population-quality` has a row for each of the first two thousand iterations. After that, the distance between two rows grows to a thousandth of the iterations so far. The curve keeps its shape, and a run with a billion iterations has about 15,000 rows.

## Limits

- A problem has a single objective.
- The program keeps every solution that improved the best one in its memory until the run ends. This matters for solutions of many megabytes only.
- An algorithm keeps a population as its state, as `GeneticAlgorithm` and `EvolutionStrategy` do.
- `System.Text.Json` reads the data of a job and writes the best candidate. Put a `JsonConverter` attribute on a type that needs another form.

## Documentation

- [HeuristicLib documentation](https://heuristiclib.github.io/)
- [Source code and issues](https://github.com/heal-research/HeuristicLib)
