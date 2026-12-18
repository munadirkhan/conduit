namespace Conduit.Triage.Model;

/// <summary>
/// The JSON document produced by <c>scan</c> and consumed by <c>verify</c> and <c>report</c>.
/// </summary>
/// <remarks>
/// Property declaration order is the JSON property order and is part of the contract with the
/// orchestrator. Files are sorted by path before serialization so that two scans of an unchanged
/// tree produce byte-identical manifests apart from <see cref="ScannedAtUtc"/>.
/// </remarks>
public sealed class ScanManifest
{
    /// <summary>Always <c>conduit-triage</c>; identifies the producing tool.</summary>
    public string Tool { get; init; } = Cli.TriageVersion.ToolName;

    /// <summary>Version of the tool that produced the manifest.</summary>
    public string ToolVersion { get; init; } = Cli.TriageVersion.Value;

    /// <summary>When the scan started, in UTC.</summary>
    public DateTime ScannedAtUtc { get; init; }

    /// <summary>Absolute path of the directory that was scanned.</summary>
    public string Root { get; init; } = string.Empty;

    /// <summary>Whether subdirectories were included.</summary>
    public bool Recursive { get; init; }

    /// <summary>Number of entries in <see cref="Files"/>.</summary>
    public int FileCount { get; init; }

    /// <summary>Number of entries in <see cref="Errors"/>.</summary>
    public int ErrorCount { get; init; }

    /// <summary>Number of files whose declared extension disagrees with the detected type.</summary>
    public int MismatchCount { get; init; }

    /// <summary>Every file seen, sorted by path.</summary>
    public List<FileEntry> Files { get; init; } = [];

    /// <summary>Everything that could not be processed, sorted by path.</summary>
    public List<ScanError> Errors { get; init; } = [];
}
