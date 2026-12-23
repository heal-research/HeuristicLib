# HeuristicLib.Server

A server that takes searches as jobs and runs each of them in a container of its own. The same server works on your own computer, on another one that you reach by its name, and on a cluster. A client only knows its address and does not notice where a run happens.

The jobs come from [images](../HeuristicLib.Worker/README.md) that bring their own problems and operators, so the server never loads code of a user. It stores runs and results in SQLite or PostgreSQL, takes images from any container registry, signs users in with OpenID Connect and leaves the scheduling of a cluster to Kubernetes.

> [!WARNING]
> HeuristicLib is in alpha, and the server is new. Its formats, its settings and the tables of its database can change between prereleases.

## Try it

You need Docker, the .NET SDK and Python. Run the commands from the root of the repository. The first two build the images of the server and of a program with test functions. Replace `x64` by `arm64` when the computer has an ARM processor.

```bash
dotnet publish src/HeuristicLib.Server --os linux --arch x64 -c Release -t:PublishContainer
dotnet publish samples/StandardProblems --os linux --arch x64 -c Release -t:PublishContainer
echo "Images__0=standard-problems" > src/HeuristicLib.Server/deploy/compose/server.env
docker compose --file src/HeuristicLib.Server/deploy/compose/compose.yaml up --detach --wait
python src/HeuristicLib.Server/client.py
```

On Linux, the server needs to know the group that can use Docker. Write it into a second file before `docker compose up`:

```bash
echo "DOCKER_GROUP=$(getent group docker | cut -d: -f3)" > src/HeuristicLib.Server/deploy/compose/.env
```

The client submits a batch of runs, waits for it and compares the results. Open `http://localhost:5080` to follow the runs in a browser. If something does not work, `docker compose --file src/HeuristicLib.Server/deploy/compose/compose.yaml logs server` tells why.

Each release publishes the server as `ghcr.io/heal-research/heuristiclib-server`, with the version as its tag. To use it, leave out the first command and [name the image](deploy/compose/README.md#change-the-settings) in `.env` as `SERVER_IMAGE`.

Stop the server with `docker compose --file src/HeuristicLib.Server/deploy/compose/compose.yaml stop`, or [remove it](deploy/compose/README.md#stop-and-clean-up).

## Choose where runs happen

| Place                | How                                                                                                                          |
| -------------------- | ---------------------------------------------------------------------------------------------------------------------------- |
| Your computer        | Use the Compose file as above. The server works in the background and starts again together with Docker                      |
| Your own programs    | Start the server without Docker, as [below](#run-programs-without-containers)                                                |
| Another computer     | Use the Compose file there, and decide [who can use it](deploy/compose/README.md#share-a-computer). Clients pass its address |
| A cluster or a cloud | Apply the [Kubernetes files](deploy/kubernetes/README.md)                                                                    |

### Run programs without containers

The server can also start .NET programs as normal processes. The name of an image is then the path of the program. `dotnet run` starts in the folder of the server, so a relative path begins there. Stop the containers from above before, because both use the same port:

```bash
dotnet build samples/StandardProblems -c Release
dotnet run --project src/HeuristicLib.Server -- --Launcher:Kind=Process --Launcher:WorkerUrl=http://localhost:5080 --Images:0=../../samples/StandardProblems/bin/Release/net10.0/HEAL.HeuristicLib.Samples.StandardProblems.dll
```

> [!WARNING]
> Such a program can do everything that you can, and nothing limits its cores and its memory. Use this only for programs of your own.

## Submit runs

| Request                                             | Answer                                                                                             |
| --------------------------------------------------- | -------------------------------------------------------------------------------------------------- |
| `GET /images`, `GET /images/{id}`                   | The approved images, or one with its problems, result tables and the JSON Schema of configurations |
| `POST /runs`                                        | The new run                                                                                        |
| `GET /runs`                                         | The latest runs. Filter them with `batch`, `status` and `project`, and continue with `before`      |
| `GET /runs/{id}`, `GET /runs/{id}/history`          | One run as submitted and where it stands, or everything that happened to it                        |
| `GET /runs/{id}/results`                            | All results, also during the run. Add `/{name}` for one of them                                    |
| `GET /runs/{id}/events`                             | The progress as server-sent events                                                                 |
| `POST /runs/{id}/cancel`, `POST /runs/{id}/restart` | The run. A canceled run keeps its results, and a restarted one replaces them                       |
| `DELETE /runs/{id}`                                 | Nothing. The server ends the run if necessary and forgets it                                       |
| `POST /batches`                                     | The new batch, for `{"name": …, "runs": […]}`. The server stores all runs or none                  |
| `GET /batches`, `GET /batches/{id}`                 | How many runs have each status                                                                     |
| `GET /batches/{id}/runs.csv`                        | A table with the labels, seed and quality of each run                                              |
| `POST /batches/{id}/cancel`, `…/restart`, `DELETE`  | Nothing. The restart covers the runs that failed or were canceled                                  |

`/openapi/v1.json` describes all of them for tools that generate clients. A run needs an image, one of its problems and a [configuration document](https://heuristiclib.github.io/reference/configuration-format.html):

```json
{
  "image": "standard-problems",
  "problem": "test-function",
  "data": { "function": "rastrigin", "dimension": 10 },
  "configuration": { "version": 1, "root": { "type": "GeneticAlgorithm", "parameters": { … } } },
  "seed": 42,
  "labels": { "strength": "0.1" },
  "resources": { "cores": 1, "memoryMegabytes": 512, "maximumSeconds": 3600 },
  "project": "scheduling",
  "priority": "low"
}
```

Everything after the configuration is optional. The labels tell the runs of a batch apart, on the page of the batch and in its table.

The same request with the same seed gives the same results on every computer with the same kind of processor. This does not hold for a run that ends at its time limit, because a faster computer gets further.

The page of an image lists the components that a configuration can use. The [algorithms](https://heuristiclib.github.io/reference/algorithms.html) and [operators](https://heuristiclib.github.io/reference/operators.html) of HeuristicLib are described in its documentation, and those of an image by its author.

A C# program can hand over an algorithm that it has configured in code. This gives the value of `configuration` as text:

```csharp
var catalog = ConfigurationCatalog.Discover(typeof(GeneticAlgorithm<>).Assembly);
var configuration = ConfigurationJson.Write(catalog.Export(algorithm));
```

A run is `queued`, `running`, `completed`, `canceled` or `failed`. Only its image can check the configuration and the data. A run that the image rejects ends as `failed`, with the reason in `message` and the report on the configuration in `report`. A run that reaches its time limit ends as `canceled`.

A request that cannot work gets one of these answers at once. Those with status 400, 409 and 429 give the reason in `detail`:

| Status | Reason                                                                                                                                                                                                                                                                         |
| ------ | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| 400    | The request is malformed, has an unknown field, or names an image, a problem or a project that the user cannot use. The same holds for more resources than `Limits:Maximum`, a configuration of more than 100,000 characters, more than 50 labels, or a label of more than 200 |
| 401    | The token is missing or not valid                                                                                                                                                                                                                                              |
| 403    | The run belongs to somebody else, or only an administrator can do this                                                                                                                                                                                                         |
| 404    | The run does not exist, or the user cannot see it                                                                                                                                                                                                                              |
| 409    | The run has finished already and cannot be canceled, or has not finished and cannot start again                                                                                                                                                                                |
| 413    | The request is larger than `Limits:RequestMegabytes`                                                                                                                                                                                                                           |
| 429    | The user has more unfinished runs than `Limits:OpenRuns`                                                                                                                                                                                                                       |

### Read the results

A result is a `table` or a `value`. The table `best-quality` has a row for each improvement, and `population-quality` describes the population over time:

```json
{
  "kind": "table",
  "name": "best-quality",
  "columns": [
    { "name": "evaluations", "type": "integer" },
    { "name": "quality", "type": "real", "objective": "minimize" }
  ],
  "rows": [
    [100, 31.2],
    [200, 27.9]
  ]
}
```

The value `best-solution` holds the best candidate and names its `type`, so that a client can choose how to show it. JSON has no number for infinity and NaN, so they appear as `{"$real": "Infinity"}`.

The event stream sends new rows of the tables and changes of the status:

```text
event: rows
data: {"result":"best-quality","firstRow":14,"rows":[[2100,3.4]]}

event: status
data: {"status":"completed"}
```

The stream ends after a final status. When another program had to take over the run, the stream starts again at the first row. It ends early when the server restarts. A client then sends the `id` of the last event as `Last-Event-ID`, as browsers do, and continues there.

## Offer images

A program becomes an image with [HeuristicLib.Worker](../HeuristicLib.Worker/README.md) and one command. Publish it to a registry that the server can reach:

```bash
dotnet publish samples/ShiftPlanning --os linux --arch x64 -c Release -t:PublishContainer -p:ContainerRegistry=ghcr.io -p:ContainerRepository=your-group/shift-planning -p:ContainerImageTag=1.0
```

An administrator approves it on the page **Images**, with `POST /images` and `{"name": "ghcr.io/your-group/shift-planning:1.0"}`, or in the settings. The server resolves the tag to the digest of the exact image. A later push under the same tag changes nothing until someone approves the name again. The server then starts the image once to ask what it can run.

The names in the settings are approved again whenever the server starts. A name with a digest, such as `ghcr.io/your-group/shift-planning@sha256:…`, keeps the exact image also then.

`DELETE /images/{id}` withdraws an image, also one from the settings. Runs that already started continue, and a run that would start later fails.

Registries of GitHub, GitLab, Docker Hub, Microsoft and Quay work, as do others that follow the OCI standard, such as Harbor. A private registry needs its credentials in the settings, best a token that can only read.

A name that starts with the host of a registry, such as `ghcr.io/…`, always means the image in that registry. A name without one, such as `shift-planning`, means an image on the same computer, and otherwise one on Docker Hub. A cluster has no images of its own, so it always asks a registry.

## Decide who can use it

| `Access:Mode`   | Clients                                                                                                                                                                  |
| --------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `Anonymous`     | Everyone who reaches the server is an administrator. This is the default, so the server accepts connections from its own computer only. All users of this computer count |
| `Token`         | Clients send one of the tokens from the settings as a bearer token                                                                                                       |
| `OpenIdConnect` | Users sign in at an OpenID Connect provider, such as the Keycloak in the example below                                                                                   |

Each run belongs to a project. The members of the project can read it, its owner and administrators can change it, and nobody else sees it. A request without a project uses the first one of the user. Administrators approve images and manage the runs of everyone.

With OpenID Connect, the groups of a user decide:

| Setting in `Access:OpenIdConnect` | Meaning                                                                                                                                                            |
| --------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `ProjectPrefix`                   | The start of the names of groups that are projects, `project-` by default. The group `project-vision` gives access to the project `vision`                         |
| `AdministratorGroup`              | The group of the administrators. Nobody is an administrator without it                                                                                             |
| `DefaultProject`                  | The project of users who are in no such group. They cannot submit runs without it                                                                                  |
| `NameClaim`                       | The claim with the name of a user, `preferred_username` by default. Choose `sub` if the provider does not keep these names unique or if users can change their own |

At some providers, every user can create groups. Choose a prefix there that users cannot use, or let the provider send roles instead and name their claim in `GroupClaim`.

The provider must know the server:

- The web page is a confidential client with the authorization code flow. Its redirect address is `https://runs.example.org/signin-oidc`. Enter its name and secret as `ClientId` and `ClientSecret`.
- Scripts use a second, public client with the device authorization grant. Enter its name as `DeviceClientId`.
- The access tokens of the second client name the server as their audience, which is `heuristiclib` unless you change `Audience`.
- The groups are in the ID tokens of the first client and in the access tokens of the second.

The Compose files contain a Keycloak [to try the sign-in](deploy/compose/README.md#try-the-sign-in), whose settings are an example of all this. `client.py` shows how a script signs in without a password of its own. It prints a link, and the user confirms there in any browser.

> [!WARNING]
> The server speaks HTTP without encryption. Put a reverse proxy or an ingress with a certificate in front of it before tokens travel through a network.

## Configure the server

A setting comes from the command line as `--Limits:Attempts=5`, from an environment variable as `Limits__Attempts=5`, or from a file `appsettings.json` beside the program. `ServerOptions.cs` describes all of them. The most important ones are:

| Setting                                          | Meaning                                                                                                                              |
| ------------------------------------------------ | ------------------------------------------------------------------------------------------------------------------------------------ |
| `Urls`                                           | The addresses that the server listens on, `http://localhost:5080` by default                                                         |
| `Images:0`, `Images:1`, …                        | Images to approve at the start                                                                                                       |
| `Database:Provider`, `Database:ConnectionString` | `Sqlite` or `Postgres`. SQLite without a connection string uses a file in the application data of the user                           |
| `Launcher:Kind`                                  | `Docker`, `Kubernetes` or `Process`                                                                                                  |
| `Launcher:WorkerUrl`                             | The address under which a started program reaches the server                                                                         |
| `Launcher:Cores`, `Launcher:MemoryMegabytes`     | What all runs share. The default leaves one core and a quarter of the memory of this computer free, and Kubernetes decides by itself |
| `Registries:0:Host`, `…:Username`, `…:Password`  | The credentials of a private registry                                                                                                |
| `Limits:Default:…`                               | `Cores`, `MemoryMegabytes` and `MaximumSeconds` of a run that requests none. They are 1 core, 1024 MB and one day                    |
| `Limits:Maximum:…`                               | The most that a run can request, which is 16 cores, 65,536 MB and 14 days                                                            |
| `Limits:OpenRuns`                                | How many unfinished runs a user can have, 20,000 by default                                                                          |
| `Limits:Attempts`                                | How often a run can lose its program before it fails, 3 by default                                                                   |
| `Limits:KeepDays`                                | After how many days the server deletes finished runs. It keeps them forever by default                                               |

SQLite serves one server with a few dozen simultaneous runs. Use PostgreSQL for more runs or for several replicas.

### Who comes next

Projects share the computer equally, however many runs each of them submits. Within a project, a higher priority comes first, and then its users share equally. On a cluster, [Kueue](deploy/kubernetes/README.md#share-the-cluster) decides between projects and also counts what each of them used in the last days.

### Monitoring

The server sends metrics, traces and logs with OpenTelemetry when `OTEL_EXPORTER_OTLP_ENDPOINT` names a collector. The Compose files contain a Grafana [with a dashboard](deploy/compose/README.md#watch-the-server). `/health/live` and `/health/ready` tell a platform whether the server works.

### Another platform

An `ILauncher` connects the server to a platform. It starts a program, lists the programs that exist, removes one, finds the exact image behind a name and says how much the platform can run. The program that starts the server registers it:

```csharp
await using var app = await ServerApp.CreateAsync(args, services => services.AddSingleton<ILauncher, SlurmLauncher>());
await app.RunAsync();
```

## How it works

```mermaid
flowchart LR
  client[Client or browser] -->|HTTP| server[Server]
  server --> database[(PostgreSQL or SQLite)]
  server -->|starts and removes| platform[Docker or Kubernetes]
  platform -->|runs| program[Program of one run]
  registry[Image registry] --> platform
  program -->|fetches its job, sends its results| server
```

- **A program calls the server, and never the other way round.** It gets an address and a token for its one run, fetches the job and sends its results. A platform only has to start a container, so any platform can take part, and the computers of a cluster need no open port.
- **The database is the only memory.** Every two seconds, and after each change, the server compares the runs in the database with the programs that exist and corrects the difference. It can therefore stop at any moment. Several replicas can work at the same time, and no replica has a special role.
- **Programs do not depend on the server.** While it is unreachable, a program continues its search. It keeps its results and tries for up to an hour to deliver them.
- **A lost program cannot do damage.** Each start on a run is an attempt with a number, and only the latest one can store results. A computer that everyone took for dead can come back, and its program ends at its next message.
- **Each message counts once.** Messages have a sequence number, so the server recognizes one that a program repeats because it missed the answer.

A program that crashes would crash again, so its run fails at once with the last lines of its error output. A run starts again when its computer failed or was switched off. When the platform cannot start a program at all, the server tries it four more times, after 5, 20, 80 and 320 seconds.

### Check an installation

`deploy/check.py` tests a running server from the outside, with an image that fails in every way a run can. It does not work with normal processes, because they have no memory limit. Publish the image like the others, approve `faulty-image` as an administrator, and run the check:

```bash
dotnet publish test/Fixtures/FaultyImage --os linux --arch x64 -c Release -t:PublishContainer
python src/HeuristicLib.Server/deploy/check.py http://localhost:5080
```

## Limits

- A run that starts again starts from its beginning, because the state of an algorithm cannot be stored yet.
- The [limits of images](../HeuristicLib.Worker/README.md#limits) apply.
- The server creates the tables of an empty database, but it cannot change those of another version. It refuses to start with them. To keep the results before an update, export the tables of the batches or keep the old server.
- The keys for the cookies of signed-in users lie unencrypted in the database. Restrict who can read it.
- The containers contain the mistakes of an author you know. They are not enough to run images from strangers.
- When the server runs without a container of its own, the containers of runs can reach the network. A program can then also use the server like a client, unless the server requires tokens.
- The Compose file gives the server access to the Docker engine, which amounts to full control of the computer.
