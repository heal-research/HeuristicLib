# Configuration document format

Look up how configuration documents, experiment grids, descriptions, reports and compatibility answers are written as JSON, and what the JSON Schema of documents covers. Use this page when you write a client, such as an editor or a script in another language, that works with configurations without loading HeuristicLib.

`ConfigurationJson.Write` and `ConfigurationJson.Read` convert between a `ConfigurationDocument` and this JSON. `ConfigurationGridJson` does the same for an [experiment grid](#experiment-grids). `ToJson` writes a description, a validation report or the matches of a compatibility query, and nothing reads these back. The formats are experimental. Keep the library version next to saved documents, because [a later version may not read them](#versions). [Configuration documents](/guide/configuration/documents) shows how to edit a document in C#.

## The envelope

A document is a JSON object with three fields:

| Field         | Required | Holds                                                       |
| ------------- | -------- | ----------------------------------------------------------- |
| `version`     | Yes      | A positive integer. The current format is `1`.              |
| `root`        | Yes      | The root definition                                         |
| `definitions` | No       | Named definitions, keyed by an identifier that is not blank |

A definition is an object with a `type`, the catalog identifier, and an optional `parameters` object that maps each document key to a value. Keys are case-sensitive and not blank. The writer omits empty `parameters` and empty `definitions`.

This document holds the same nudge mutator twice in a pipeline. The mutator is the example of [Authoring discoverable configurations](/extend/configuration):

```json
{
  "version": 1,
  "root": {
    "type": "PipelineOperator",
    "parameters": {
      "ChildOperators": [
        {
          "$ref": "node1"
        },
        {
          "$ref": "node1"
        }
      ]
    }
  },
  "definitions": {
    "node1": {
      "type": "Example.NudgeMutator",
      "parameters": {
        "MaxDegreeOfParallelism": 1,
        "Moves": 1,
        "Step": 0.25
      }
    }
  }
}
```

The writer emits compact JSON. It is indented here for reading. The writer puts `version`, `root` and `definitions` in this order, `type` before `parameters`, and sorts the keys of every map ordinally.

The `type` is the full identifier, such as `RealVector.UniformMutator`. A catalog does not accept `UniformMutator`, because several components can have this name and a document should mean the same in every program. The report names the full identifiers that fit the slot.

The `type` of a generic configuration is its identifier without type arguments. Only an argument that a document chooses by name is stored, as a setting. A catalog infers the others from the slots and children, and `CheckExport` reports a node whose type this inference would not restore.

## References and identity

A reference is an object with the single field `$ref`, which names a definition of the same document. Every reference to one definition denotes one node, so building the document above creates one mutator that both pipeline positions hold. Each inline definition is a node of its own, even when two of them are equal.

Exporting a graph writes a configuration that the graph holds in several places as a named definition and refers to it from each place. It names these definitions `node1`, `node2` and so on, in the order it first meets the second use. It compares configurations by reference, not by equality. The pipeline `nudge.Then(nudge)` gives the document above. The pipeline `nudge.Then(nudge with { })` holds two equal but separate mutators and gives two inline definitions.

A reference states that the configuration is the same node. Whether executors are shared stays a matter of the configuration graph, such as the `Shared` setting of a [sharing algorithm](/guide/fundamentals/configurations#sharing-executors).

Reading resolves no types and no references. A document keeps an unknown type, an unknown setting or a broken link when it is read and written back. `ConfigurationDocument.ValidateReferences()` reports missing definitions and cycles, such as `root.Child: Missing definition 'missing'.` A catalog reports unknown types and settings when it checks or builds the document.

`ValidateReferences()` starts at the root and follows each reference when it first encounters it. It then checks any unvisited definitions in ordinal order by identifier. Within each node it visits map keys in ordinal order and list items by ascending index. For a cycle it reports the reference that leads back to a definition still being visited.

## Nesting depth

A catalog accepts at most 64 levels of nested configurations. The root and each named definition start at level 1, and a configuration is one level deeper than the configuration that holds it. A reference adds a level like an inline definition, a list item is as deep as a single child, and settings add none. When several chains reach a shared definition, the longest one counts. Definitions that nothing refers to are limited as well.

`CheckBuild` reports the first configuration beyond the limit instead of checking the rest, and `Build` throws with the same diagnostic. For a chain of 65 pipelines and mutators linked by references, the report reads:

```text
definitions["level65"]: exceeds the maximum depth of 64 nested configurations. Flatten the composition, for example by listing its steps in one pipeline.
```

- **A cycle or a missing definition is reported first.** The depth is checked once every reference resolves.
- **A compatibility query on a draft throws** when what remains without the queried child is too deep. If a reference in the draft is missing or cyclic, the query does not follow references and limits only inline nesting.
- **Exporting has the same limit.** `CheckExport` reports a configuration graph that could not be built again.
- **JSON text has its own limit.** Its objects and arrays can nest 64 deep, which a chain of inline list items reaches at 21 configurations. Name the deeper definitions and refer to them, because references keep the JSON flat.

## Size and report length

A catalog accepts at most 10,000 configurations below the root, including the root itself. A shared definition counts at each of its places, because a validation or a comparison also visits it at each of them. Sharing on every level doubles the number each time, so a chain of 13 pipelines that each refer to the next one twice exceeds the limit. Definitions that the root does not reach do not count.

`CheckBuild` and `CheckExport` report the root, and `Build`, `Export` and a compatibility query on a draft throw:

```text
root: describes more than 10000 configurations, counting a shared one at each of its places. Share fewer composed configurations.
```

If a reference in the draft is missing or cyclic, the query counts only the configurations that the root holds inline.

An exported document contains the defaults that a hand-written one leaves out, and they count too. A document just below the limit can therefore build a configuration that is too large to save.

A report lists at most 1,000 findings. If there are more, its last entry has the code `omitted-findings` and the empty location, and its message says so.

## Values

The JSON form of a value determines its kind. The setting that receives it is not part of the document.

| JSON                                                 | Value                                                     |
| ---------------------------------------------------- | --------------------------------------------------------- |
| `null`                                               | An explicit null. Omit the key to leave it unset.         |
| `true`, `false`                                      | A boolean                                                 |
| A string                                             | Text                                                      |
| A number without `.`, `e` or `E`                     | An integer of any size                                    |
| A number with `.`, `e` or `E`                        | A real number, which must be finite and not round to zero |
| An array                                             | A sequence, in order                                      |
| An object with `type`                                | An inline definition                                      |
| `{"$ref": "id"}`                                     | A reference to a definition                               |
| `{"$integer": …}`, `{"$real": …}`, `{"$decimal": …}` | A tagged number                                           |
| `{"$data": {…}}`                                     | Structured data that has a reserved key                   |
| Any other object                                     | Structured data                                           |

So `1` is an integer, while `1.0` and `1e2` are real numbers.

### Tagged numbers

JavaScript and many other JSON clients store every number as a binary64 double. They cannot keep a large integer exactly, and they can write `1.0` back as `1`. The writer therefore tags the numbers that plain JSON cannot carry through such a client. The tag's value is a string.

| Value                                              | JSON                                                               |
| -------------------------------------------------- | ------------------------------------------------------------------ |
| An integer from −(2⁵³ − 1) to 2⁵³ − 1, such as `1` | `1`                                                                |
| A larger integer, such as `ulong.MaxValue`         | `{"$integer":"18446744073709551615"}`                              |
| A real number with a fraction, such as `0.25`      | `0.25`                                                             |
| A whole real number, such as `1.0`                 | `{"$real":"1"}`                                                    |
| Negative zero                                      | `{"$real":"-0"}`                                                   |
| Infinity and NaN                                   | `{"$real":"Infinity"}`, `{"$real":"-Infinity"}`, `{"$real":"NaN"}` |
| A decimal number, such as `0.125m`                 | `{"$decimal":"0.125"}`                                             |

The tag keeps a choice between alternatives intact. Gaussian mutation reads `Positions` as a count for `1` and as a fraction for `{"$real":"1"}`. The reader also accepts a tag on a number that needs none, such as `{"$integer":"5"}`. A `$decimal` must be exact: digits beyond the precision of `decimal` are an error unless they are trailing zeros.

### Escaped data

The keys `type`, `$ref`, `$integer`, `$real`, `$decimal` and `$data` are reserved. An object with one of them is a definition or a tagged value, and a tagged object has no other field. Structured data that has a reserved key is wrapped in `$data`, so data with the fields `type` and `radius` becomes `{"$data":{"radius":2,"type":"circle"}}`. The writer wraps each level that needs it. Data whose field `outer` holds `{"$ref": "x"}` becomes `{"outer":{"$data":{"$ref":"x"}}}`. Keys of structured data can be blank.

### Text

Text and keys are Unicode strings. The writer rejects text or a key that holds an unpaired UTF-16 surrogate, because a JSON encoder would replace it with U+FFFD and could make two keys equal. The reader rejects such text and keys as well, also when JSON escapes the surrogate. A character setting takes a string of one UTF-16 code unit outside the surrogate range, such as `"ä"`. Use a string setting for text that needs more code units.

## Experiment grids

A grid document describes an [experiment](/guide/configuration/grids). It has its own envelope:

| Field                | Required | Holds                                                                                          |
| -------------------- | -------- | ---------------------------------------------------------------------------------------------- |
| `version`            | Yes      | A positive integer. The current format is `1`.                                                 |
| `grids`              | Yes      | A list of at least one grid                                                                    |
| `definitions`        | No       | Named definitions for all grids, as in a configuration document                                |
| `repetitions`        | No       | How often each candidate runs on each problem, from 1. The default is `1`.                     |
| `seed`               | No       | The random seed, from 0 to 2⁶⁴ − 1. Without it, the program chooses one.                       |
| `shareRandomStreams` | No       | Whether candidates share the random stream of a problem and repetition. The default is `true`. |

A grid is a definition or a reference with an optional field `vary`. Without `vary`, it is a single candidate. `vary` holds a map from [parameter path](/guide/configuration/documents#edit-by-path) to dimension, or a list of such maps. A map stands for all combinations of its dimensions, and a list for the combinations of each map in turn. An empty map stands for the unchanged configuration.

A dimension has one of three forms:

- **A list of values.** Any value of a document can be listed, in the order in which it is tried. A definition or a reference in the list can have a `vary` of its own, whose paths start at that configuration. The names `linear` and `geometric` have no meaning inside the list.
- **`{"linear": {"start": …, "stop": …, "step": …}}`.** Each number is the sum of the one before and the step.
- **`{"geometric": {"start": …, "stop": …, "factor": …}}`.** Each number is the product of the one before and the factor.

Both sequences include `stop` and stand for the list that a person would write:

| Sequence                                             | Values                  |
| ---------------------------------------------------- | ----------------------- |
| `{"linear":{"start":10,"stop":30,"step":10}}`        | `10, 20, 30`            |
| `{"linear":{"start":0.1,"stop":0.3,"step":0.1}}`     | `0.1, 0.2, 0.3`         |
| `{"linear":{"start":5,"stop":1,"step":-2}}`          | `5, 3, 1`               |
| `{"geometric":{"start":0.1,"stop":100,"factor":10}}` | `0.1, 1.0, 10.0, 100.0` |
| `{"geometric":{"start":16,"stop":64,"factor":2}}`    | `16, 32, 64`            |

- **Three integers give integers.** Otherwise all values are real, so that a setting such as `Positions` never mixes counts with fractions.
- **A sequence must reach `stop`.** Otherwise the message names the last value before it, or explains that this value equals `stop` only after rounding. The sums of a linear sequence are exact. The products of a geometric sequence can reach `stop` after rounding to a binary64 double, so `{"start":1,"stop":2,"factor":1.4142135623730951}` gives three values.
- **The bounds of a geometric sequence are nonzero and have the same sign.** Its factor is positive and not one.
- **Decimal numbers need a list.** A sequence takes integers of at most 100 digits and finite real numbers.

### Order of the candidates

The candidates of the grids follow each other. Within a map, the paths are sorted ordinally and the last one changes fastest. A path such as `Selector` therefore applies before `Selector.TournamentSize`. The settings that a value varies itself come directly after that value. The position of a candidate is its `ParameterCandidateIndex` in an experiment that gets one grid for each candidate.

A value applies to a copy of the grid's configuration. A path through a reference changes the named definition for this candidate, at all places where the candidate uses it. A grid that is a reference stands for the definition itself, so a candidate that refers to this definition again has a cyclic reference. A path cannot lead through a configuration that the document does not state, such as a default.

A path must not replace what another path sets. Shared definitions make this possible for paths that look different. The report has the code `overwritten-setting`.

### Number of candidates

A grid document describes at most 10,000 candidates, and a path has at most 64 steps. Each candidate has the limits of a [configuration document](#size-and-report-length) of its own. Too many candidates are reported before any of them exists:

```text
grids[0].vary: gives more than 10000 candidates. Vary fewer settings or list fewer values.
```

`CheckGrid` first reports what is wrong with the dimensions. Only when these are sound does it check the candidates, and it reports equal findings once.

## Setting values

A document stores a value independently of the setting that receives it. An editor can save `256` in a draft. A catalog reports the value when it checks the document against a setting of type `byte`. The `integer` shape does not state the range.

| Setting type                                             | Accepts                                                                          |
| -------------------------------------------------------- | -------------------------------------------------------------------------------- |
| Signed and unsigned 8- to 128-bit integers, `BigInteger` | An integer in the type's range                                                   |
| `Half`, `float`, `double`                                | A real number, rounded to the type. An integer that the type represents exactly. |
| `decimal`                                                | A tagged decimal. An integer in range.                                           |
| `bool`                                                   | A boolean                                                                        |
| `string`                                                 | Text                                                                             |
| `char`                                                   | Text of one UTF-16 code unit outside the surrogate range                         |
| An enumeration                                           | The case-sensitive name of a member                                              |
| `CountOrFraction`                                        | An integer count or a real fraction                                              |
| `RealVector`, `ObjectiveVector`, `ValueArray<double>`    | A sequence of real numbers or exactly representable integers                     |
| `TimeSpan`                                               | An object with the real number `Seconds`, such as `{"Seconds": 90}`              |

- **A real number stays finite and nonzero.** A finite number that overflows the setting type to infinity is an error, and so is a nonzero number that rounds to zero. Negative zero, the infinities and NaN keep their meaning.
- **A plain fraction is a binary real.** It cannot initialize a `decimal` setting. Use `{"$decimal":"0.1"}` instead.
- **Null needs a nullable setting.** Explicit null and an omitted key differ. An omitted key leaves the default in place.

`CheckBuild` reports a value that does not fit at the setting's path. The code separates a number that the setting cannot represent from a value of the wrong kind:

| Setting       | Value                       | Code                 | Diagnostic                                           |
| ------------- | --------------------------- | -------------------- | ---------------------------------------------------- |
| `int Moves`   | `{"$integer":"2147483648"}` | `value-out-of-range` | `root.Moves: cannot be represented by this setting.` |
| `double Step` | `{"$decimal":"0.25"}`       | `invalid-value`      | `root.Step: expected a real number.`                 |
| `double Step` | `9007199254740993`          | `value-out-of-range` | `root.Step: cannot be represented by this setting.`  |
| `double Step` | `null`                      | `invalid-value`      | `root.Step: null is not permitted.`                  |

A setting of another type takes the form its converter describes, as [Add a setting type](/extend/configuration-advanced#add-a-setting-type) explains. Where that form names a real or decimal number, an integer that converts exactly is accepted too.

## Diagnostics

Checks report diagnostics. Each one has a code, a location and a message. Choose a response by the code and show the message to the user. The wording of a message can change, but the meaning of its code does not.

### Locations

A location is a list of segments. Each segment is a name, a zero-based index or a key. In C#, `diagnostic.Location.Segments` holds them and `diagnostic.Path` formats them as text:

| Path                                        | Points to                                                      |
| ------------------------------------------- | -------------------------------------------------------------- |
| `root.Children[1]`                          | The second item of a list of the root definition               |
| `root.Area["center.x"]`                     | A field of structured data                                     |
| `definitions["mutation.v2"].Child`          | An input of a named definition, whichever reference reached it |
| `definitions["mutation.v2"]."Mutator.Rate"` | An input whose name is not an identifier                       |
| `version`                                   | The version in the envelope                                    |
| `grids[0].vary["Mutator.Rate"][1]`          | The second value of a setting that a grid varies               |

Follow the segments instead of parsing the text. A key keeps its exact characters in its segment. A location can name an input that is missing from the document or that the configuration does not declare.

The segments leave out two parts of the document JSON. A name after a definition selects an entry of its `parameters`, so `root.Mutator` is at `root`, `parameters`, `Mutator`. A key selects a field of structured data, also inside a `$data` object. A location does not continue through a reference. It starts again at `definitions` and the identifier.

The text is for display. `FindCompatible` and `WithParameterValue` take a [path from the root definition](/guide/configuration/documents#edit-by-path), such as `Mutator` instead of `root.Mutator`. They reach a named definition through a slot that refers to it.

A location in a document starts at `root`, `definitions` or `version`, and in a grid document at `grids`, `definitions` or `version`. The field `vary` is a name. When it holds a list of maps, the index of the map follows, such as `grids[0].vary[1]["Mutator.Rate"]`. A sequence is located at `linear` or `geometric`. `CheckExport` and run validation check a configuration graph, so their locations are relative to the checked configuration, such as `ChildOperators[1].Moves`. The path of that configuration itself is empty. `Validate` on a catalog locates each entry by its identifier as a key, such as `["RealVector.GaussianMutator"]`.

### Codes

`ConfigurationCodes` defines the codes for documents, catalogs and exports:

| Code                    | Meaning                                                                                     |
| ----------------------- | ------------------------------------------------------------------------------------------- |
| `unsupported-version`   | The library does not read this document version.                                            |
| `missing-reference`     | A reference names a definition that the document does not contain.                          |
| `cyclic-reference`      | A definition or configuration contains itself.                                              |
| `excessive-depth`       | Configurations are nested [too deeply](#nesting-depth).                                     |
| `excessive-size`        | The document describes [too many configurations](#size-and-report-length) or candidates.    |
| `unknown-configuration` | The catalog does not expose this configuration.                                             |
| `missing-input`         | A required setting or child is not supplied.                                                |
| `unknown-input`         | The configuration does not declare this input.                                              |
| `invalid-value`         | The value is null or has the wrong kind or form, or its converter rejects it.               |
| `value-out-of-range`    | The setting cannot represent this number.                                                   |
| `runtime-only`          | Only the host can supply this input, such as a callback.                                    |
| `unrepresentable-value` | The catalog has no portable form for this value, setting type or chosen option.             |
| `incompatible-type`     | A configuration or a chosen option does not fit its slot, its other inputs or all its uses. |
| `unresolved-type`       | The slot and the children do not determine a type argument.                                 |
| `ambiguous-binding`     | A configuration fits its slot in more than one way.                                         |
| `unrestorable-type`     | An exported document would not restore the type of this configuration.                      |
| `invalid-declaration`   | A configuration type declares its inputs incorrectly.                                       |
| `invalid-dimension`     | A setting of a grid has no values, or its sequence is malformed.                            |
| `unknown-path`          | A path of a grid is malformed or leads to no setting of a stated configuration.             |
| `overwritten-setting`   | A varied setting replaces another one or a configuration on its path.                       |

`ValidationCodes` defines the codes for [validating a configuration graph](/guide/fundamentals/invariants-and-validation):

| Code                     | Meaning                                                             |
| ------------------------ | ------------------------------------------------------------------- |
| `invalid-setting`        | The configuration cannot run with the value of this setting.        |
| `invalid-configuration`  | The configuration cannot run, and no single setting is at fault.    |
| `unsupported-execution`  | The configuration was not written for the types of this execution.  |
| `incompatible-invariant` | An operator and the search space disagree about an invariant.       |
| `omitted-findings`       | The report is [too long](#size-and-report-length) to list them all. |

A component can report [codes of its own](/extend/writing-operators#check-your-own-settings).

### Reports

`ToJson` on a `ValidationReport` writes the findings in the order of the report. The JSON has its own format version, currently `1`:

```json
{
  "version": 1,
  "isValid": false,
  "diagnostics": [
    {
      "code": "missing-input",
      "location": [
        { "name": "definitions" },
        { "key": "mutation.v2" },
        { "name": "ChildOperators" },
        { "index": 0 },
        { "name": "Step" }
      ],
      "path": "definitions[\"mutation.v2\"].ChildOperators[0].Step",
      "message": "missing required setting."
    }
  ]
}
```

Each object of `location` is one segment with a single field, `name`, `index` or `key`. The list is empty when the finding concerns the checked configuration itself. `path` is the text form of the location.

`JsonSerializer` writes a report in the same format, also [inside a message of the host](/guide/interop/configuration#send-the-messages).

Ignore fields that you do not know and show the message of a code that you do not know. HeuristicLib can add both without changing the version.

### Reading errors

Reading fails with a `JsonException` whose message starts with a JSON path, such as `$.extra` for an extra envelope field, `$.root.other` for an extra definition field and `$.root.parameters.a` for a duplicate key.

## Versions

A reader accepts any positive integer version and keeps it. Writing the document back preserves the number. A document of a later format can still fail to read, for example when it adds envelope or definition fields. A catalog checks and builds only version `1` and reports any other:

```text
version: The document has format version 2, but this library reads versions up to 1. Update the library to read it.
```

Reading reports the same message at `$.version` when it fails for a document of a later version.

There is no promise for saved documents before the first stable release of HeuristicLib: the format, an identifier or the meaning of a setting can change in any version. From the first stable release on, later versions keep reading format `1`. HeuristicLib does not migrate documents.

## Descriptions

A [description](/guide/configuration/descriptions) tells a client which inputs a catalog entry accepts. Its JSON has its own format version, currently `1`. The [Python client example](/guide/interop/configuration#write-a-client) reads this JSON to find required child slots.

The nudge mutator has the following description.

```json
{
  "version": 1,
  "id": "Example.NudgeMutator",
  "description": "Moves random coordinates up or down by `Step`.",
  "isBound": true,
  "parameters": [
    {
      "key": "Step",
      "description": "The distance of one move.",
      "required": true,
      "nullable": false,
      "participation": "setting",
      "shape": {
        "kind": "real"
      }
    },
    {
      "key": "Moves",
      "description": "The number of moves. Each one draws its coordinate anew.",
      "required": false,
      "nullable": false,
      "participation": "setting",
      "shape": {
        "kind": "integer"
      },
      "defaultValue": 1
    },
    {
      "key": "MaxDegreeOfParallelism",
      "description": "The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for `ParallelOptions.MaxDegreeOfParallelism`.",
      "required": false,
      "nullable": false,
      "participation": "setting",
      "shape": {
        "kind": "integer"
      },
      "defaultValue": 1
    }
  ]
}
```

| Field           | Holds                                                                                                                                                                                  |
| --------------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `id`            | The catalog identifier, which a definition's `type` names                                                                                                                              |
| `description`   | What the entry or input does, as [plain text](#help-texts). Absent when its assembly declares none.                                                                                    |
| `isBound`       | Whether all type arguments are known. It says nothing about missing settings.                                                                                                          |
| `parameters`    | The inputs in presentation order: the type's own, then the inherited ones                                                                                                              |
| `key`           | The case-sensitive document key                                                                                                                                                        |
| `required`      | Whether a document must supply the key. A required input can still accept null.                                                                                                        |
| `nullable`      | Whether the input accepts an explicit null                                                                                                                                             |
| `participation` | `setting` for a value, `child` for a child configuration and `reference` for a link to an existing node                                                                                |
| `shape`         | The structure of the accepted value                                                                                                                                                    |
| `defaultValue`  | The value that an omitted input takes, written like a document value, also for a child. Absent when unknown or when a document cannot hold it, and JSON null for a known null default. |

### Help texts

A `description` is plain text for a reader, in English for the library's own components. Code is in backticks, so a client can format it or link it:

| In backticks               | Stands for                                                        |
| -------------------------- | ----------------------------------------------------------------- |
| `` `MutationRate` ``       | Another input of the same component, by its document key          |
| `` `null` ``, `` `true` `` | A value, as in JSON                                               |
| `` `Plus` ``               | A name that an enumeration setting takes                          |
| `` `BitSwapMutator` ``     | Another type, by its C# name, which can differ from an identifier |
| `` `1 / length` ``         | Other code or a formula                                           |

The texts can change with every release, so do not depend on their wording.

### Shapes

Every shape has a `kind`. Some kinds add a field:

| `kind`          | Added field    | Example                                                                                        |
| --------------- | -------------- | ---------------------------------------------------------------------------------------------- |
| `boolean`       |                | A `bool` setting                                                                               |
| `integer`       |                | Any integral setting. The shape does not state the range.                                      |
| `real`          |                | A `Half`, `float` or `double` setting                                                          |
| `decimal`       |                | A `decimal` setting                                                                            |
| `text`          |                | A `string` or `char` setting                                                                   |
| `enumeration`   | `choices`      | `["Either","Increase"]` for the `Direction` choice of a directed nudge                         |
| `choice`        | `alternatives` | `{"Count":{"kind":"integer"},"Fraction":{"kind":"real"}}` for `Positions` of Gaussian mutation |
| `sequence`      | `element`      | `{"kind":"real"}` for a `RealVector`, `{"kind":"configuration"}` for `ChildOperators`          |
| `object`        | `fields`       | `{"Maximum":{"kind":"real"},"Minimum":{"kind":"real"}}` for a step range                       |
| `configuration` |                | A child slot, such as `MutationStrengthAdaptation` of Gaussian mutation                        |
| `runtime`       |                | A delegate or cancellation token that the host supplies at run time                            |
| `unknown`       |                | A setting type that the catalog cannot describe                                                |

- **A choice names its alternatives.** Supply the value in the form of one alternative. The names only describe it, so `Positions` takes `2` or `0.5`, not a name.
- **A type argument chosen by name is an enumeration.** Its `choices` hold the option names. The description stays unbound, because only a document selects the type argument.
- **A configuration shape does not name the contract that its slot requires.** To offer candidates, a host queries the slot and sends the matches, as [Finding compatible components](/guide/configuration/compatibility) shows.
- **A list of children or references is a sequence of configurations.** `participation` tells them apart.

## Compatibility answers

`ToJson` on the matches of a [compatibility query](/guide/configuration/compatibility) writes one object for each match, in the order of the query. The JSON has its own format version, currently `1`. For the mutation slot of a genetic algorithm on a bounded search space, it contains these matches:

```json
{
  "version": 1,
  "matches": [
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
}
```

`compatibility` is `compatible`, `conditional` or `incompatible`. A compatible match has no `reason`. The answer omits the descriptions, so ask for the description of the entry that the user selects.

An entry can fail several requirements. The reason names the first one that the query checks:

| Code                    | Decision     | Meaning                                                                         |
| ----------------------- | ------------ | ------------------------------------------------------------------------------- |
| `incompatible-type`     | Incompatible | The entry does not implement the slot's contract or does not accept its types.  |
| `invalid-declaration`   | Incompatible | The entry declares its inputs incorrectly.                                      |
| `unsupported-execution` | Incompatible | The entry was not written for the types of this execution.                      |
| `ambiguous-binding`     | Conditional  | The entry fits the open slot in more than one way.                              |
| `unresolved-type`       | Conditional  | The slot does not determine a type argument of the entry.                       |
| `unresolved-slot`       | Conditional  | The slot itself is still open.                                                  |
| `execution-unknown`     | Conditional  | The query did not name the problem or search state that the entry depends on.   |
| `instance-required`     | Conditional  | The entry has its own support check, which only a constructed instance can run. |
| `children-required`     | Conditional  | Support depends on the children that are still to be selected.                  |

## JSON Schema

`catalog.ToJsonSchema<TRoot>(problem)` writes a schema of the [2020-12 draft](https://json-schema.org/draft/2020-12) for the documents that build a `TRoot`. The [interop guide](/guide/interop/configuration#give-the-client-a-schema) shows its use. The entry for the nudge mutator reads:

```json
{
  "description": "Moves random coordinates up or down by `Step`.",
  "type": "object",
  "properties": {
    "type": { "const": "Example.NudgeMutator" },
    "parameters": {
      "type": "object",
      "properties": {
        "Step": { "description": "The distance of one move.", "$ref": "#/$defs/real" },
        "Moves": {
          "description": "The number of moves. Each one draws its coordinate anew.",
          "$ref": "#/$defs/integer",
          "default": 1
        },
        "MaxDegreeOfParallelism": {
          "description": "The most batch items processed at once: 1 processes them in order, -1 lets the runtime decide, as for `ParallelOptions.MaxDegreeOfParallelism`.",
          "$ref": "#/$defs/integer",
          "default": 1
        }
      },
      "required": ["Step"],
      "additionalProperties": false
    }
  },
  "required": ["type", "parameters"],
  "additionalProperties": false
}
```

`$defs` holds one such entry for each slot and for each component in the types that its slot gives it. The names of the entries can change with the catalog, so do not store links to them. All links start at the root of the schema. To use the schema inside another one, move its `$defs` to the root of the outer schema. A deeply nested default can take the schema beyond 64 levels, the most that `System.Text.Json` reads unless its `MaxDepth` is raised.

Two keywords explain the documents and restrict nothing:

- `description` holds the [help text](#help-texts) of a component or an input. Where a setting accepts an integer or a real number, it also tells how to write a whole real number.
- `default` is the value that an omitted input takes, in the form that a document uses. It is absent in the same cases as `defaultValue` in a [description](#descriptions).

The schema accepts every document that `CheckBuild` accepts. It relies on the shapes that the catalog's converters describe, so a value that a converter reads without describing it is rejected. With a problem or execution signature, it also rejects components that do not support the run. Only `CheckBuild` or the validation of a run finds the following problems:

| Problem                                                           | Found by       |
| ----------------------------------------------------------------- | -------------- |
| A number that the setting's type cannot represent                 | `CheckBuild`   |
| A reference without a definition or to a definition that misfits  | `CheckBuild`   |
| An unknown component, setting or value inside a named definition  | `CheckBuild`   |
| A value of the described shape that its converter rejects         | `CheckBuild`   |
| Children that require different types from each other             | `CheckBuild`   |
| A type that neither the slot nor the children determine           | `CheckBuild`   |
| More than 64 nested configurations                                | `CheckBuild`   |
| A setting outside its meaningful range, such as a negative number | Run validation |

The schema treats `1.0` as an integer, as the draft prescribes. The reader treats it as a real number, which an integer setting does not accept.
