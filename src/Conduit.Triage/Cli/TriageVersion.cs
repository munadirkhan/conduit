namespace Conduit.Triage.Cli;

/// <summary>
/// The tool's reported version.
/// </summary>
/// <remarks>
/// Held as a constant rather than read from assembly metadata so that the string embedded in every
/// manifest is stable and byte-for-byte predictable. Keep it in step with
/// <c>&lt;Version&gt;</c> in Conduit.Triage.csproj.
/// </remarks>
public static class TriageVersion
{
    /// <summary>The semantic version of this build, e.g. <c>1.0.0</c>.</summary>
    public const string Value = "1.0.0";

    /// <summary>The tool identifier written to the <c>tool</c> field of every manifest.</summary>
    public const string ToolName = "conduit-triage";
}
