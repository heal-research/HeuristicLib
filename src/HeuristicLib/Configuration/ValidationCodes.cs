using HEAL.HeuristicLib.Execution;

namespace HEAL.HeuristicLib;

/// <summary>The codes of the findings that validating a configuration graph reports, for a client to decide how to respond.</summary>
/// <remarks>
/// A code stays the same when the wording of a message changes. A configuration of your own can report a code of its own
/// through <see cref="ValidationContext.Require(bool, IParameter, string, string)"/>.
/// </remarks>
public static class ValidationCodes
{
    /// <summary>A setting has a value the configuration cannot run with. Reported at the setting.</summary>
    public const string InvalidSetting = "invalid-setting";

    /// <summary>The configuration cannot run, and no single setting is at fault. Reported at the configuration.</summary>
    public const string InvalidConfiguration = "invalid-configuration";

    /// <summary>A configuration was not written for the execution it is placed in. Reported at the configuration responsible.</summary>
    /// <remarks>A catalog's compatibility query also gives it as the reason that a candidate's declared types reject the queried execution.</remarks>
    public const string UnsupportedExecution = "unsupported-execution";

    /// <summary>An operator does not keep an invariant the search space requires, or requires one the space does not guarantee.</summary>
    public const string IncompatibleInvariant = "incompatible-invariant";

    /// <summary>The report is too long to list every finding. Reported last, at the empty location, with the number of findings left out.</summary>
    public const string OmittedFindings = "omitted-findings";
}
