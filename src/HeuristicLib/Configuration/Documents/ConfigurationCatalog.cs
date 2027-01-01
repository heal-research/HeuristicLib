using System.Reflection;
using System.Text.Json;
using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib.Configuration;

/// <summary>One host's selection of configurations, type options and setting converters.</summary>
public sealed class ConfigurationCatalog
{
    private readonly ConfigurationSettings settings;
    private readonly Dictionary<Type, string> identifiers = [];

    /// <summary>Case-sensitive identifiers mapped to the exposed types, including open generic definitions.</summary>
    public IReadOnlyDictionary<string, Type> Types { get; }

    /// <summary>The types that semantic choices can select, including generic definitions, mapped to their option names.</summary>
    /// <remarks>An option name is unique among the options that fit one choice. Options of different choices can share a name.</remarks>
    public IReadOnlyDictionary<Type, string> Options => settings.Options;

    private ConfigurationCatalog(IEnumerable<(string Id, Type Type)> declarations, ConfigurationSettings settings)
    {
        this.settings = settings;
        var types = new Dictionary<string, Type>(StringComparer.Ordinal);
        foreach (var (id, type) in declarations)
        {
            if (!types.TryAdd(id, type))
                throw new InvalidOperationException($"'{id}' identifies both {types[id]} and {type}.");
            identifiers.Add(type, id);
        }
        Types = types.AsReadOnly();
    }

    /// <summary>
    /// Collects the public types in the selected assemblies that declare their own <see cref="ConfigurationAttribute"/>,
    /// <see cref="ConfigurationOptionAttribute"/> or <see cref="ConfigurationConverterAttribute"/>.
    /// </summary>
    /// <remarks>Only select trusted assemblies. Discovery creates the converters, and construction invokes the exposed types' code.</remarks>
    /// <exception cref="InvalidOperationException">An identifier is ambiguous, two converters claim one setting type or a converter cannot be created.</exception>
    public static ConfigurationCatalog Discover(params Assembly[] assemblies)
    {
        var exported = assemblies.Distinct().SelectMany(assembly => assembly.GetExportedTypes()).ToArray();
        var declarations = exported.SelectMany(type => type.GetCustomAttributes<ConfigurationAttribute>(inherit: false)
            .Select(declaration => (declaration.Id, type)));
        return new(declarations, ConfigurationSettings.Discover(exported));
    }

    /// <summary>Returns a catalog with a converter for an additional setting type.</summary>
    /// <remarks>Built-in and discovered conversions are fixed. Register the converter for the underlying type of a nullable setting.</remarks>
    public ConfigurationCatalog WithConverter<T>(IConfigurationValueConverter<T> converter)
    {
        return new(Types.Select(pair => (pair.Key, pair.Value)), settings.With(converter));
    }

    /// <summary>Restricts discovery, construction and export to a subset of this catalog's configurations.</summary>
    /// <remarks>Options and converters stay available. Use <see cref="WhereOption"/> to restrict the options.</remarks>
    public ConfigurationCatalog Where(Func<string, Type, bool> include)
    {
        return new(Types.Where(pair => include(pair.Key, pair.Value)).Select(pair => (pair.Key, pair.Value)), settings);
    }

    /// <summary>Restricts the options that semantic choices offer, read and export, by option name and type.</summary>
    /// <remarks>A configuration whose choice has no option left can no longer be described, which <see cref="Validate"/> reports.</remarks>
    public ConfigurationCatalog WhereOption(Func<string, Type, bool> include)
    {
        return new(Types.Select(pair => (pair.Key, pair.Value)), settings.WhereOption(include));
    }

    /// <summary>Checks the declarations retained by this host.</summary>
    /// <remarks>
    /// Each finding has the code <see cref="ConfigurationCodes.InvalidDeclaration"/> and is located at the identifier of its
    /// entry. Open declarations may need further checks after binding a concrete slot.
    /// </remarks>
    public ValidationReport Validate()
    {
        var diagnostics = new List<ValidationDiagnostic>();
        foreach (var id in Types.Keys.Order(StringComparer.Ordinal))
            TryDescribe(id, diagnostics);
        return ValidationReport.Of(diagnostics);
    }

    private ConfigurationDescription? TryDescribe(string id, List<ValidationDiagnostic>? diagnostics = null)
    {
        var (description, error) = ConfigurationDescription.Attempt(() => Describe(id));
        if (error is not null)
            diagnostics?.Add(new ValidationDiagnostic(ConfigurationCodes.InvalidDeclaration, ValidationLocation.Empty.AtKey(id), error));
        return description;
    }

    /// <summary>Describes a selected configuration. Bind a slot to refine generic inputs.</summary>
    public ConfigurationDescription Describe(string id)
    {
        return Types.TryGetValue(id, out var type)
            ? new ConfigurationDescription(id, type, settings, Types)
            : throw new InvalidOperationException($"Unknown configuration '{id}'.");
    }

    /// <summary>Checks every describable candidate for a closed root contract before a document exists.</summary>
    public ValueArray<ConfigurationMatch> FindCompatible(Type rootType, ExecutionSignature? execution = null)
    {
        RequireRootType(rootType);
        return FindMatches(rootType, execution);
    }

    /// <summary>Checks every describable candidate for a closed root contract that is to solve a problem.</summary>
    /// <remarks>Each algorithm is checked with the search state that it declares. An entry that also depends on another search state stays conditional.</remarks>
    public ValueArray<ConfigurationMatch> FindCompatible(Type rootType, ProblemSignature problem)
    {
        RequireRootType(rootType);
        return FindMatches(rootType, problem);
    }

    /// <summary>Checks every describable candidate for a child slot, including conditional and incompatible matches.</summary>
    /// <param name="slot">The child or child list to populate. A reference selects an existing node instead.</param>
    /// <param name="execution">The execution at this slot, after any parent mappings, if known.</param>
    public ValueArray<ConfigurationMatch> FindCompatible(ParameterDescription slot, ExecutionSignature? execution = null)
    {
        if (slot.Participation != ParameterParticipation.Child)
            throw NotAChildSlot(slot, nameof(slot));
        return FindMatches(slot.ValueType, execution);
    }

    /// <summary>Inspects a child slot in a draft. Only the owners along the path need to be present.</summary>
    /// <remarks>
    /// The matches describe what can replace the slot's current child, so that child does not constrain them. Siblings and
    /// other uses of a referenced definition still do. The optional execution describes the target slot. No constructor or
    /// instance mapping is invoked. If a reference in the draft is missing or cyclic, the limits below count only what the
    /// configurations hold inline.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The remaining draft nests more than 64 configurations or describes more than 10,000, or an owner along the path cannot be described.</exception>
    public ValueArray<ConfigurationMatch> FindCompatible<TRoot>(ConfigurationDocument document, string path, ExecutionSignature? execution = null)
        where TRoot : class, IConfigurationNode
    {
        return FindCompatible(document, path, typeof(TRoot), execution);
    }

    /// <summary>Inspects a draft slot for a root contract selected by the host at runtime.</summary>
    public ValueArray<ConfigurationMatch> FindCompatible(ConfigurationDocument document, string path, Type rootType, ExecutionSignature? execution = null)
    {
        RequireRootType(rootType);
        var (slot, _) = new ConfigurationBinder(Types, document.WithoutOccurrence(path), settings).ResolveSlot(rootType, path);
        return FindCompatible(slot, execution);
    }

    /// <summary>Inspects a child slot in a draft that is to solve a problem.</summary>
    /// <remarks>
    /// The problem is that of the root, unlike an execution, which describes the slot. The algorithm around the slot determines
    /// the search state. Below an owner that is not fully bound yet or that can give its children another problem, the
    /// execution counts as unknown. Otherwise the query works like the one that takes an execution.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The remaining draft nests more than 64 configurations or describes more than 10,000, or an owner along the path cannot be described.</exception>
    public ValueArray<ConfigurationMatch> FindCompatible<TRoot>(ConfigurationDocument document, string path, ProblemSignature problem)
        where TRoot : class, IConfigurationNode
    {
        return FindCompatible(document, path, typeof(TRoot), problem);
    }

    /// <summary>Inspects a draft slot for a root contract selected by the host at runtime.</summary>
    /// <inheritdoc cref="FindCompatible{TRoot}(ConfigurationDocument, string, ProblemSignature)" path="/remarks|/exception"/>
    public ValueArray<ConfigurationMatch> FindCompatible(ConfigurationDocument document, string path, Type rootType, ProblemSignature problem)
    {
        RequireRootType(rootType);
        var (slot, execution) = new ConfigurationBinder(Types, document.WithoutOccurrence(path), settings).ResolveSlot(rootType, path, problem);
        if (slot.Participation != ParameterParticipation.Child)
            throw NotAChildSlot(slot, nameof(path));
        return FindMatches(slot.ValueType, execution);
    }

    private static ArgumentException NotAChildSlot(ParameterDescription slot, string argument) => new($"'{slot.Name}' is not a child slot.", argument);

    internal ValueArray<ConfigurationMatch> FindMatches(Type slot, KnownExecution? execution)
    {
        var matches = new List<ConfigurationMatch>();
        foreach (var id in Types.Keys.Order(StringComparer.Ordinal))
        {
            var candidate = TryDescribe(id);
            if (candidate is not null)
                matches.Add(ConfigurationMatch.For(candidate, slot, execution));
        }
        return matches.ToValueArray();
    }

    private static void RequireRootType(Type rootType)
    {
        if (rootType.ContainsGenericParameters || rootType.IsValueType || !typeof(IConfigurationNode).IsAssignableFrom(rootType))
            throw new ArgumentException("Expected a closed configuration class or interface.", nameof(rootType));
    }

    /// <summary>Writes a JSON Schema for the documents that build a <typeparamref name="T"/>, for an editor or a client in another language.</summary>
    /// <remarks>
    /// <para>
    /// The schema follows the 2020-12 draft. For each slot it lists the configurations that <see cref="FindCompatible(Type, ExecutionSignature?)"/>
    /// does not rule out, with their settings. It relies on the shapes that the host's converters describe and, where a type
    /// argument is open, on descriptors named after their parameters, as <see cref="Describe"/> does.
    /// </para>
    /// <para>
    /// Every document that <see cref="CheckBuild{T}"/> accepts satisfies the schema, unless a component rejects the given
    /// execution. A document that satisfies the schema can still fail the check, for example with a number outside the range
    /// of its setting. The schema checks only the form of the named definitions.
    /// </para>
    /// <para>
    /// The keyword <c>description</c> holds the help text of each configuration and input, and <c>default</c> the value that an
    /// omitted input takes, as in <see cref="ConfigurationDescription.ToJson"/>.
    /// </para>
    /// </remarks>
    /// <param name="execution">The execution of the root, if known. It narrows the slots whose owners pass it on.</param>
    /// <exception cref="JsonException">An identifier, a document key, an option name or a help text contains an unpaired surrogate.</exception>
    public string ToJsonSchema<T>(ExecutionSignature? execution = null) where T : class, IConfigurationNode
    {
        return ToJsonSchema(typeof(T), execution);
    }

    /// <summary>Writes a JSON Schema for the documents that build a <typeparamref name="T"/> to solve a problem.</summary>
    /// <remarks>
    /// Each algorithm and the slots below it are checked with the search state that the algorithm declares. Otherwise the
    /// schema is the one that <see cref="ToJsonSchema{T}(ExecutionSignature?)"/> describes.
    /// </remarks>
    /// <inheritdoc cref="ToJsonSchema{T}(ExecutionSignature?)" path="/exception"/>
    public string ToJsonSchema<T>(ProblemSignature problem) where T : class, IConfigurationNode
    {
        return ToJsonSchema(typeof(T), problem);
    }

    /// <summary>Writes a JSON Schema for the documents of a root contract, selected by the host at runtime, that are to solve a problem.</summary>
    /// <inheritdoc cref="ToJsonSchema{T}(ProblemSignature)" path="/remarks|/exception"/>
    public string ToJsonSchema(Type rootType, ProblemSignature problem)
    {
        RequireRootType(rootType);
        return new ConfigurationSchema(this, settings).Create(rootType, problem).ToJsonString();
    }

    /// <summary>Writes a JSON Schema for the documents of a root contract selected by the host at runtime.</summary>
    /// <inheritdoc cref="ToJsonSchema{T}(ExecutionSignature?)" path="/remarks|/param|/exception"/>
    public string ToJsonSchema(Type rootType, ExecutionSignature? execution = null)
    {
        RequireRootType(rootType);
        return new ConfigurationSchema(this, settings).Create(rootType, execution).ToJsonString();
    }

    /// <summary>Checks a document against a root slot without invoking configuration constructors.</summary>
    /// <remarks>
    /// Uses the host's converters. The findings have codes of <see cref="ConfigurationCodes"/>. A document can nest at most
    /// 64 configurations and describe at most 10,000, counting the root and following references.
    /// Constructors, property defaults and execution validation can still fail separately.
    /// </remarks>
    public ValidationReport CheckBuild<T>(ConfigurationDocument document) where T : class, IConfigurationNode
    {
        return CheckBuild(document, typeof(T));
    }

    /// <summary>Checks a document without constructing it for a root contract selected by the host at runtime.</summary>
    public ValidationReport CheckBuild(ConfigurationDocument document, Type rootType)
    {
        RequireRootType(rootType);
        var report = CheckDocument(document);
        return report.IsValid ? new ConfigurationReader(Types, document, settings).Check(rootType) : report;
    }

    private static ValidationReport CheckDocument(ConfigurationDocument document)
    {
        if (document.Version != ConfigurationDocument.CurrentVersion)
        {
            return new ValidationReport([new ValidationDiagnostic(ConfigurationCodes.UnsupportedVersion, ValidationLocation.Empty.Then("version"),
                ConfigurationDocument.NewerVersion(document.Version))]);
        }
        var references = document.ValidateReferences();
        if (!references.IsValid)
            return references;
        var depth = document.ValidateDepth();
        return depth.IsValid ? document.ValidateSize() : depth;
    }

    /// <summary>Constructs the root and its children, preserving identity for references to the same definition.</summary>
    /// <typeparam name="T">Expected configuration or slot type used to infer generic arguments.</typeparam>
    /// <remarks>Execution compatibility must still be checked in the context of the problem and run.</remarks>
    public T Build<T>(ConfigurationDocument document) where T : class, IConfigurationNode
    {
        return (T)Build(document, typeof(T));
    }

    /// <summary>Constructs a document for a root contract selected by the host at runtime.</summary>
    public IConfigurationNode Build(ConfigurationDocument document, Type rootType)
    {
        return Build(document, rootType, out _);
    }

    /// <summary>Constructs the root and also returns the instance of each named definition that it uses.</summary>
    /// <param name="document">The document to construct.</param>
    /// <param name="named">
    /// The instances by the identifiers of the document, for example to read the result of an analyzer from a run. They are
    /// already placed in the root.
    /// </param>
    /// <inheritdoc cref="Build{T}(ConfigurationDocument)" path="/typeparam|/remarks"/>
    public T Build<T>(ConfigurationDocument document, out IReadOnlyDictionary<string, IConfigurationNode> named) where T : class, IConfigurationNode
    {
        return (T)Build(document, typeof(T), out named);
    }

    /// <summary>Constructs a document for a root contract selected by the host at runtime and also returns its named instances.</summary>
    /// <inheritdoc cref="Build{T}(ConfigurationDocument, out IReadOnlyDictionary{string, IConfigurationNode})" path="/param"/>
    public IConfigurationNode Build(ConfigurationDocument document, Type rootType, out IReadOnlyDictionary<string, IConfigurationNode> named)
    {
        RequireRootType(rootType);
        CheckDocument(document).ThrowIfInvalid();
        var reader = new ConfigurationReader(Types, document, settings);
        var root = reader.Build(rootType);
        RequireExposed(root, "", new HashSet<IConfigurationNode>(ReferenceEqualityComparer.Instance));
        named = reader.Named;
        return root;
    }

    /// <summary>Checks all candidates of a grid document for a root slot without invoking configuration constructors.</summary>
    /// <remarks>
    /// <para>
    /// Each finding is located in the grid document, such as <c>grids[0].vary["Selector.TournamentSize"][1]</c>, and is listed
    /// once although it concerns several candidates. Findings about the dimensions themselves come first: a report with one of
    /// them says nothing yet about the candidates. The grids of a document can give at most 10,000 candidates together, which
    /// is checked before any is created.
    /// </para>
    /// <para>
    /// A definition or a value that no candidate uses is not checked. The candidates must still be checked for a problem, as
    /// <c>CheckRun</c> does.
    /// </para>
    /// </remarks>
    public ValidationReport CheckGrid<T>(ConfigurationGridDocument document) where T : class, IConfigurationNode
    {
        return CheckExpansion<T>(ConfigurationGridExpansion.Of(document));
    }

    private ValidationReport CheckExpansion<T>(ConfigurationGridExpansion expansion) where T : class, IConfigurationNode
    {
        return ValidationReport.OfDistinct(expansion.Findings.IsEmpty
            ? expansion.Candidates().SelectMany(FindingsOf)
            : expansion.Findings);

        IEnumerable<ValidationDiagnostic> FindingsOf(GridCandidate candidate)
        {
            if (candidate.Findings.IsEmpty && !candidate.ContainsOwnDefinition)
                return CheckBuild<T>(candidate.Document).Diagnostics.Select(candidate.Locate);
            // A path that stops at a missing definition is not at fault itself.
            var references = candidate.ValidateReferences();
            return references.IsValid ? candidate.Findings : references.Diagnostics.Select(candidate.Locate);
        }
    }

    /// <summary>Constructs the candidates of a grid document in order.</summary>
    /// <remarks>
    /// <para>
    /// Grids and lists expand in their given order. The paths of a map are sorted by their characters, and the values of the
    /// last path change fastest. The order is thus independent of the order of JSON properties. The position of a candidate
    /// is its <c>ParameterCandidateIndex</c> in an experiment with one grid per candidate.
    /// </para>
    /// <para>The candidates share no configuration with each other, also where the document shares a definition.</para>
    /// <para>
    /// To check the candidates with <c>CheckRun</c>, build them as <see cref="IAlgorithm{TCandidate, TSearchState}"/> and not
    /// as a specific algorithm type.
    /// </para>
    /// </remarks>
    /// <exception cref="InvalidOperationException"><see cref="CheckGrid{T}"/> reports a finding, or a constructor fails.</exception>
    public ImmutableArray<ParameterCandidate<T>> BuildGrid<T>(ConfigurationGridDocument document) where T : class, IConfigurationNode
    {
        var expansion = ConfigurationGridExpansion.Of(document);
        CheckExpansion<T>(expansion).ThrowIfInvalid();
        return [.. expansion.Candidates().Select((candidate, i) =>
        {
            try
            {
                return new ParameterCandidate<T>(Build<T>(candidate.Document), candidate);
            }
            catch (InvalidOperationException error)
            {
                throw new InvalidOperationException($"Parameter candidate {i} ({candidate}): {error.Message}", error);
            }
        })];
    }

    // A constructor can supply a child that the document omitted, such as the GA's default selector. This includes reference
    // lists such as Sharing.Shared, although execution does not traverse them, because their entries can hold such a child too.
    private void RequireExposed(IConfigurationNode node, string path, HashSet<IConfigurationNode> visited)
    {
        if (!visited.Add(node))
            return;
        var type = node.GetType();
        if (!identifiers.ContainsKey(type.IsGenericType ? type.GetGenericTypeDefinition() : type))
            throw new InvalidOperationException($"{path}: {ExecutionSignature.Name(type)} is not exposed by this catalog.");
        foreach (var (name, parameter) in TypeChoice.Declared(type))
            settings.RequireOption(type.GetGenericArguments()[parameter.GenericParameterPosition], ParameterPathResolution.Combine(path, name));
        foreach (var parameter in node.GetParameters().Where(parameter => !ParameterDescription.IsSetting(parameter)))
        {
            var location = ParameterPathResolution.Combine(path, parameter.Name);
            var value = parameter.GetValue(node);
            if (value is IConfigurationNode child)
                RequireExposed(child, location, visited);
            if (value is not IReadOnlyList<IConfigurationNode> list)
                continue;
            for (var i = 0; i < list.Count; i++)
                RequireExposed(list[i], $"{location}[{i}]", visited);
        }
    }

    /// <summary>Checks whether the current graph can be exported by this catalog, independently of run validation.</summary>
    /// <remarks>
    /// Also reports a declaration that construction could not restore, such as a parameter that <see cref="IConfigurationNode.GetParameters"/>
    /// returns but no static list declares, a null that a document may not supply, and a graph that nests more than 64
    /// configurations or holds more than 10,000. Once everything else can be saved, it reports each node whose type arguments construction would not infer again from the document. This assumes
    /// that the host requests the exact type of the root. For a less specific root type, call
    /// <see cref="CheckBuild(ConfigurationDocument, Type)"/> on the exported document.
    /// </remarks>
    public ValidationReport CheckExport(IConfigurationNode root)
    {
        return new ConfigurationWriter(Types, identifiers, settings).Check(root);
    }

    /// <summary>Captures the effective settings of a configuration graph, including defaults and shared references.</summary>
    /// <exception cref="InvalidOperationException"><see cref="CheckExport"/> reports a problem.</exception>
    public ConfigurationDocument Export(IConfigurationNode root)
    {
        return new ConfigurationWriter(Types, identifiers, settings).Write(root);
    }

    /// <summary>Captures a configuration graph and stores the given configurations as definitions with the given names.</summary>
    /// <param name="root">The configuration to save.</param>
    /// <param name="named">Configurations below the root, such as an analyzer whose result a program reads after loading.</param>
    /// <exception cref="ArgumentException">
    /// A name is blank, two names have the same configuration, or the root does not hold a named one.
    /// </exception>
    /// <inheritdoc cref="Export(IConfigurationNode)" path="/exception"/>
    public ConfigurationDocument Export(IConfigurationNode root, IReadOnlyDictionary<string, IConfigurationNode> named)
    {
        return new ConfigurationWriter(Types, identifiers, settings, named).Write(root);
    }
}
