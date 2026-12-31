# Integrating external applications

Let a program outside .NET choose and configure HeuristicLib searches, such as a Python script, a browser editor or the client of a web service. The program exchanges JSON with a .NET host that holds the catalog and runs the searches.

The [guide to configuration discovery and persistence](/guide/configuration/) shows catalogs, descriptions and documents inside one C# program. This page divides the same steps between a host and a client.

## Who does what

| Party        | Responsibilities                                                                                                                                                                                                            |
| ------------ | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| HeuristicLib | Describes catalog entries without CLR types, answers compatibility queries, reads and writes documents, checks and builds them, and validates and runs the search. Writes these answers as JSON.                            |
| Host         | Chooses the trusted assemblies and the entries that clients may use. Knows the problem and the execution signature. Defines the transport and the form of results. Supplies the problem and starts, limits and stores runs. |
| Client       | Shows the offered entries, collects the user's selections, edits the draft document, shows the host's feedback and requests runs.                                                                                           |

The client never loads HeuristicLib. It handles catalog identifiers and JSON only. A document cannot name a CLR type, so only the entries of the host's catalog can be built.

<ConfigurationExchange />

::: info Illustrative transport
HeuristicLib provides no server, endpoint or client library. The messages on this page are strings, and the host decides how they travel. [Send the messages](#send-the-messages) covers common transports. The [Python script](#write-a-client) runs the host and the client in one process and passes the strings directly.
:::

## Set up the host

The host in this guide runs population-based searches on the four-dimensional Sphere problem. Each public method answers one request with a JSON string.

::: details Namespaces for the host
<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/InteropDocumentationSpecs.cs#interop-host-imports{csharp}
:::

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/InteropDocumentationSpecs.cs#interop-host-setup{csharp}

The root type and the execution signature describe the runs this host performs. `Validate` checks the catalog's declarations once at startup. Restrict the catalog with `Where` to the entries that clients may choose, as [Configuration catalogs](/guide/configuration/catalogs) shows.

## Offer choices

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/InteropDocumentationSpecs.cs#interop-host-offer{csharp}

`Algorithms` answers which root entries fit the host's runs. `Choices` answers the first request of the figure. It reads the client's draft and checks every catalog entry against the slot at `path`. `ToJson` writes the identifier, decision and reason of each match, without its description.

For the `Mutator` slot of a draft genetic algorithm, the `matches` of the answer list every catalog entry. Two of them are:

```json
[
  {
    "id": "PipelineOperator",
    "compatibility": "conditional",
    "reason": {
      "code": "children-required",
      "message": "Execution support depends on the selected children."
    }
  },
  { "id": "RealVector.GaussianMutator", "compatibility": "compatible" }
]
```

The Gaussian mutator is compatible. The pipeline is conditional, like `CountedOperator` and the other wrappers. An entry that does not fit, such as a selector, is incompatible. Every entry that is not compatible carries a reason. [Finding compatible components](/guide/configuration/compatibility) explains the three decisions. A host that offers fewer entries can filter the matches before writing them.

## Describe an entry

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/InteropDocumentationSpecs.cs#interop-host-describe{csharp}

A description lists the inputs of one catalog entry, with its own format version. The mutation slot of the genetic algorithm reads:

```json
{
  "key": "Mutator",
  "description": "Mutates offspring, each with the probability `MutationRate`.",
  "required": true,
  "nullable": false,
  "participation": "child",
  "shape": { "kind": "configuration" }
}
```

A `configuration` shape does not name the contract that its slot requires. The client asks the host for candidates instead, with the request above. This host describes entries without binding them. Binding a generic entry to its slot can refine its inputs, as [Inspecting configurations](/guide/configuration/descriptions) shows. The [configuration format](/reference/configuration-format) lists every shape.

## Check a draft

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/InteropDocumentationSpecs.cs#interop-host-check{csharp}

`CheckBuild` checks a document against the host's root type and constructs nothing. For a draft whose Gaussian mutator has no settings yet, the host answers:

```json
{
  "version": 1,
  "isValid": false,
  "diagnostics": [
    {
      "code": "missing-input",
      "location": [{ "name": "root" }, { "name": "Mutator" }, { "name": "Positions" }],
      "path": "root.Mutator.Positions",
      "message": "missing required setting."
    },
    {
      "code": "missing-input",
      "location": [{ "name": "root" }, { "name": "Mutator" }, { "name": "MutationStrength" }],
      "path": "root.Mutator.MutationStrength",
      "message": "missing required setting."
    }
  ]
}
```

Once the draft supplies both settings, `isValid` is true and `diagnostics` is empty. An editor marks the input that the `location` leads to, chooses a response by the `code` and shows the `message`. The [configuration format](/reference/configuration-format#diagnostics) explains how to follow a location and lists the codes.

A request can also fail before any check. `ConfigurationJson.Read` throws a `JsonException` that names the location of malformed input, such as a definition without a `type`. `Describe` and `FindCompatible` throw for an unknown identifier or a path that names no child slot. Return these errors to the client as rejected requests.

## Give the client a schema

An editor or a language model can use a JSON Schema to propose and check documents without asking the host at each step:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/InteropDocumentationSpecs.cs#interop-host-schema{csharp}

`ToJsonSchema` describes the documents for a root type in one answer. The schema lists the entries that fit each slot, with their settings, help texts and defaults. The execution signature is optional. It removes entries that reject the host's runs. A host that runs algorithms with any search state passes a [problem signature](/guide/configuration/compatibility#choose-a-root-algorithm) instead. A schema of the whole library is long, so offer a language model only the parts that it asks for.

A generic validator for JSON Schema finds a misspelled setting, a missing one, a value of the wrong kind and a component in the wrong slot. The schema accepts every document that `CheckBuild` accepts for these runs, but not the other way round. The host still checks each document that it receives. The [configuration format](/reference/configuration-format#json-schema) lists what only the check finds.

## Run the search

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/InteropDocumentationSpecs.cs#interop-host-run{csharp}

`Build` constructs the configuration graph. A passed check does not guarantee a run. The run first validates the graph against the host's problem, as [Constructing configurations](/guide/configuration/construction) explains.

The host decides what a result contains. This one returns the best objective. Progress reports, pausing and cancellation are host features built on the [run API](/guide/execution/running-algorithms).

Treat every document as untrusted input. It can only select entries of the host's catalog, but it can still request a large population or a long run. Enforce your own limits before starting, such as a maximum generation count or a time limit, and pass a cancellation token to the run.

## Send the messages

Each answer is one JSON object. Send it as it is, for example as the `application/json` body of an HTTP response.

To put a document or an answer inside a message of your own, use the types themselves. `JsonSerializer` reads and writes a `ConfigurationDocument` in the document format. It writes a `ValidationReport`, a `ConfigurationDescription` and each `ConfigurationMatch` as their `ToJson` does, whatever naming policy the host selects:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/InteropDocumentationSpecs.cs#interop-host-message{csharp}

The host answers such a request with the same check as above:

<<< ../../../test/HeuristicLib.Tests.Docs/Configuration/InteropDocumentationSpecs.cs#interop-host-message-check{csharp}

With the web defaults of `JsonSerializer`, the answer to a valid draft reads:

```json
{ "revision": 7, "report": { "version": 1, "isValid": true, "diagnostics": [] } }
```

ASP.NET Core uses this serializer, so an endpoint can take and return these records. A malformed document fails with a `JsonException`, which a minimal API answers with status 400.

| Transport                     | Recommendation                                                                                                                                                                                             |
| ----------------------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| HTTP                          | Send the JSON as the body. An invalid draft is a successful answer to a check, so return its report with status 200.                                                                                       |
| WebSocket, SignalR or a queue | Send the same JSON as text. Add the draft's revision, so that a client can drop an answer to an older draft.                                                                                               |
| gRPC                          | Put documents and descriptions into a `string` field. A report also maps to messages, with a `oneof` for each segment.                                                                                     |
| Model Context Protocol (MCP)  | Offer finding components, checking and running as tools. Return an invalid draft's report, so that the model can correct it. A tool whose arguments are a document can use the schema as its input schema. |

::: warning Keep integers and real numbers apart
`1` is a count and `1.0` a share for a setting such as `Elites`. Do not pass a document through a type that stores every number as a double, such as `google.protobuf.Struct`. It can turn `1` into `1.0`, which selects 100 percent instead of one.
:::

## Write a client

The client below uses only Python's standard library. It reads the description of the genetic algorithm and collects its required child slots:

<<< ../../../python-samples/Documentation/configuration_exchange.py#client-describe{python}

For each slot, it asks the host which entries fit the current draft. A user interface would show the offered entries and let the user pick one. Here `selection` stands for those picks:

<<< ../../../python-samples/Documentation/configuration_exchange.py#client-choose{python}

The chosen mutator has required settings. The client reads their shapes from the mutator's description and lets the host check the draft. Then it supplies the settings and checks again:

<<< ../../../python-samples/Documentation/configuration_exchange.py#client-submit{python}

`Positions` accepts an integer count or a real fraction. Python writes `1` and `1.0` differently, and the host reads them as a count and a fraction. A JavaScript client writes both as `1`, so send `{"$real":"1"}` from such a client to select the fraction. The [configuration format](/reference/configuration-format) describes these tags.

With a valid report, a client would ask the host to run the draft. The script stops after the check.

::: details The host side of the script
The script plays the host through pythonnet. Its functions call the same catalog methods as the C# host and return the same JSON. Python calls the `ToJson` extensions through their class.

<<< ../../../python-samples/Documentation/configuration_exchange.py#host{python}

:::

To run the script, publish the interop assembly and install pythonnet as [Python interop](/guide/interop/python) describes. Then run it from the repository root:

```console
python python-samples/Documentation/configuration_exchange.py
```

## Current limits

- HeuristicLib provides no server, transport or client package. Python reaches it through pythonnet, with assemblies built from source.
- The JSON formats of documents, descriptions, matches and reports are experimental and at version `1`, and so is the schema of documents. HeuristicLib does not migrate documents, so store the library version with saved documents.
- A document describes configurations only. The host supplies the problem and its data. A description marks inputs such as callbacks and cancellation tokens with the `runtime` shape, so a client can tell that only the host can supply them.
- Compatibility decisions concern declared types. A conditional entry is confirmed only when the built search passes validation against the problem.
- Runs, progress and results have no portable format.

## Next step

[Configure a search at runtime](/examples/configuration) performs the same steps in one C# program and saves the search to a file. To make your own components appear in the host's answers, [expose your configuration](/extend/configuration).
