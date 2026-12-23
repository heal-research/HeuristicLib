# REST API

A web server that lets clients configure a search, run it and follow its progress. It shows how an application can offer HeuristicLib over HTTP. HeuristicLib itself contains no server, and the formats for runs and results belong to this sample.

```bash
dotnet run --project samples/RestApi
python samples/RestApi/client.py
```

The server listens on `http://localhost:5080`. Pass another port as `dotnet run --project samples/RestApi -- 5081` and the server's address as the argument of `client.py`.

> [!WARNING]
> The server has no authentication and accepts connections from the same computer only. It limits the number and the duration of runs, but not their memory. A document can request a population that does not fit.

## Configure a search

| Request                           | Answer                                                                                |
| --------------------------------- | ------------------------------------------------------------------------------------- |
| `GET /problems`                   | The problems that the host offers                                                     |
| `GET /components`                 | The descriptions of all catalog entries                                               |
| `GET /components/{id}`            | One description                                                                       |
| `GET /schema`                     | The JSON Schema of a configuration document                                           |
| `POST /configurations/compatible` | What fits a slot, for `{"configuration": …, "path": "Mutator"}`, or the root for `{}` |
| `POST /configurations/check`      | The report on a document, with status 200 also when the document is invalid           |

The [configuration format](https://heuristiclib.github.io/reference/configuration-format.html) describes the documents and these answers.

## Run it

| Request                  | Answer                                                                                         |
| ------------------------ | ---------------------------------------------------------------------------------------------- |
| `POST /runs`             | The new run, for `{"problem": "sphere", "configuration": …, "seed": 42}`. The seed is optional |
| `GET /runs`              | All runs that the host stores                                                                  |
| `GET /runs/{id}`         | One run with its status, seed and configuration                                                |
| `POST /runs/{id}/pause`  | The run. It pauses after the iteration in progress                                             |
| `POST /runs/{id}/resume` | The run. It continues where it paused                                                          |
| `POST /runs/{id}/cancel` | The run. Its results so far stay available                                                     |
| `DELETE /runs/{id}`      | Nothing. The host cancels the run if necessary and forgets it                                  |
| `GET /runs/{id}/results` | All results, also during the run. Add `/{name}` for one of them                                |
| `GET /runs/{id}/events`  | The progress as server-sent events                                                             |

A run is `queued`, `running`, `paused`, `completed`, `canceled` or `failed`. It belongs to the host and continues when no client is connected. The host executes a limited number of runs at once and queues the others. A paused run gives up its place.

An invalid configuration is rejected with status 422 and its report. A malformed request gets status 400, a finished run that cannot change any more 409, and a host full of unfinished runs 429.

## Read the results

A result is a `table` or a `value`:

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

A value such as `best-solution` names its `type`, so that a client can choose how to show it. The host records the same results for every run. A client cannot add an analyzer, because analyzers hold functions and a document cannot describe them.

The event stream sends new rows of the tables and changes of the status:

```text
event: rows
data: {"result":"best-quality","firstRow":14,"rows":[[2100,3.4]]}
id: Running:15,21

event: status
data: {"status":"completed"}
id: Completed:15,21
```

The stream ends after a final status. A client that reconnects with the last `id` in the `Last-Event-ID` header, as browsers do, continues after that event. Each connection reads the stored rows at its own pace, so any number of clients can follow a run without slowing it.
