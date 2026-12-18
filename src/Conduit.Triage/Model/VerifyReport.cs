namespace Conduit.Triage.Model;

/// <summary>
/// The JSON document optionally written by <c>verify</c>.
/// </summary>
public sealed class VerifyReport
{
    /// <summary>Always <c>conduit-triage</c>; identifies the producing tool.</summary>
    public string Tool { get; init; } = Cli.TriageVersion.ToolName;

    /// <summary>Version of the tool that produced the report.</summary>
    public string ToolVersion { get; init; } = Cli.TriageVersion.Value;

    /// <summary>When verification started, in UTC.</summary>
    public DateTime VerifiedAtUtc { get; init; }

    /// <summary>Absolute path of the manifest that was verified.</summary>
    public string Manifest { get; init; } = string.Empty;

    /// <summary>Scan root recorded in the manifest.</summary>
    public string Root { get; init; } = string.Empty;

    /// <summary>When the manifest was produced, in UTC.</summary>
    public DateTime ScannedAtUtc { get; init; }

    /// <summary>Number of manifest entries examined.</summary>
    public int FileCount { get; init; }

    /// <summary>Files whose digest still matches.</summary>
    public int OkCount { get; init; }

    /// <summary>Files whose digest differs.</summary>
    public int HashMismatchCount { get; init; }

    /// <summary>Files that have gone missing.</summary>
    public int MissingCount { get; init; }

    /// <summary>Files that are present but could not be read.</summary>
    public int UnreadableCount { get; init; }

    /// <summary>Files the manifest never hashed, so nothing could be compared.</summary>
    public int NotHashedCount { get; init; }

    /// <summary>Per-file outcomes, sorted by path.</summary>
    public List<VerifyResult> Results { get; init; } = [];
}
