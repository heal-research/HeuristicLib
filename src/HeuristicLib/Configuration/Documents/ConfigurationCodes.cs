namespace HEAL.HeuristicLib.Configuration;

/// <summary>
/// The codes of the findings that checking configuration documents, grids, catalogs and exports reports, and of the reasons that
/// compatibility queries give.
/// </summary>
/// <remarks>
/// A code stays the same when the wording of a message changes. Each <see cref="ValidationDiagnostic"/> places its code at
/// the <see cref="ValidationDiagnostic.Location"/> that a client can act on. A <see cref="CompatibilityReason"/> has no
/// location, because it concerns one candidate for the queried slot. It can also carry
/// <see cref="ValidationCodes.UnsupportedExecution"/>.
/// </remarks>
public static class ConfigurationCodes
{
    /// <summary>The document's format version is not one that this library reads. Reported at <c>version</c>.</summary>
    public const string UnsupportedVersion = "unsupported-version";

    /// <summary>A required setting or child is not supplied. Reported where the input belongs.</summary>
    public const string MissingInput = "missing-input";

    /// <summary>A definition supplies an input that its configuration does not declare.</summary>
    public const string UnknownInput = "unknown-input";

    /// <summary>A value is null or has the wrong kind or form for its input, such as text for a number, or its converter rejects it.</summary>
    public const string InvalidValue = "invalid-value";

    /// <summary>A number has the right kind, but its setting cannot represent it.</summary>
    public const string ValueOutOfRange = "value-out-of-range";

    /// <summary>The catalog exposes no configuration of this identifier or, on export, of this type.</summary>
    public const string UnknownConfiguration = "unknown-configuration";

    /// <summary>A reference names a definition that the document does not contain.</summary>
    public const string MissingReference = "missing-reference";

    /// <summary>A definition depends on itself through references or, on export, a configuration contains itself.</summary>
    public const string CyclicReference = "cyclic-reference";

    /// <summary>
    /// Configurations are nested more deeply than a document permits, or a path of a grid leads deeper. Reported at the first one
    /// beyond the limit.
    /// </summary>
    public const string ExcessiveDepth = "excessive-depth";

    /// <summary>
    /// A document describes too many configurations, counting a shared one at each of its places, or grids give too many
    /// candidates.
    /// </summary>
    public const string ExcessiveSize = "excessive-size";

    /// <summary>A dimension of a grid is empty, or its sequence is malformed or does not reach its stop.</summary>
    public const string InvalidDimension = "invalid-dimension";

    /// <summary>A path of a grid is malformed or does not lead to a setting of a configuration that the document states.</summary>
    public const string UnknownPath = "unknown-path";

    /// <summary>A varied setting of a grid replaces another one or a configuration on the path of another one.</summary>
    public const string OverwrittenSetting = "overwritten-setting";

    /// <summary>The slot and the supplied children leave a type argument of a configuration undetermined.</summary>
    public const string UnresolvedType = "unresolved-type";

    /// <summary>A configuration or a chosen option does not fit its slot, its other inputs or all of its uses.</summary>
    public const string IncompatibleType = "incompatible-type";

    /// <summary>A configuration fits its slot in more than one way, so its type arguments are not determined.</summary>
    public const string AmbiguousBinding = "ambiguous-binding";

    /// <summary>On export, construction would not infer the configuration's type again from the document.</summary>
    public const string UnrestorableType = "unrestorable-type";

    /// <summary>An input takes a runtime value, such as a delegate or a cancellation token, that only the host can supply.</summary>
    public const string RuntimeOnly = "runtime-only";

    /// <summary>The catalog has no portable representation for a setting's type or, on export, for its value or a chosen option.</summary>
    public const string UnrepresentableValue = "unrepresentable-value";

    /// <summary>A configuration type declares its inputs incorrectly, so the catalog cannot describe, construct or save it.</summary>
    public const string InvalidDeclaration = "invalid-declaration";

    /// <summary>The queried slot is still open, so whether a candidate fits depends on how the slot is bound.</summary>
    public const string UnresolvedSlot = "unresolved-slot";

    /// <summary>The query names no execution, so a candidate's execution requirements remain unchecked.</summary>
    public const string ExecutionUnknown = "execution-unknown";

    /// <summary>Whether a candidate supports the queried execution depends on its settings, so only an instance can tell.</summary>
    public const string InstanceRequired = "instance-required";

    /// <summary>Whether a candidate supports the queried execution depends on the children it is given.</summary>
    public const string ChildrenRequired = "children-required";
}
