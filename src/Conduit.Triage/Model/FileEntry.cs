using System.Text.Json.Serialization;
using Conduit.Triage.Detection;

namespace Conduit.Triage.Model;

/// <summary>
/// One file as observed by a scan: its identity, its digest and its filesystem metadata.
/// </summary>
/// <remarks>
/// Property declaration order is the JSON property order, which the manifest contract pins down.
/// Do not reorder these without updating the orchestrator that consumes the manifest.
/// </remarks>
public sealed class FileEntry
{
    /// <summary>Absolute path of the file.</summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>Path relative to the scan root; the file name alone for <c>identify</c>.</summary>
    public string RelativePath { get; init; } = string.Empty;

    /// <summary>Length of the file in bytes.</summary>
    public long SizeBytes { get; init; }

    /// <summary>Lowercase hex SHA-256 of the file's contents, or <see langword="null"/> when it was not hashed.</summary>
    public string? Sha256 { get; init; }

    /// <summary>Whether hashing was skipped because the file exceeded <c>--max-size-mb</c>.</summary>
    public bool SkippedHash { get; init; }

    /// <summary>The file's extension as it appears on disk, lowercased, including the dot; empty when it has none.</summary>
    public string DeclaredExtension { get; init; } = string.Empty;

    /// <summary>Human-readable name of the type identified from the leading bytes, or <see langword="null"/> when unidentified.</summary>
    public string? DetectedType { get; init; }

    /// <summary>Canonical extension for the detected type, or <see langword="null"/> when unidentified or ambiguous.</summary>
    public string? DetectedExtension { get; init; }

    /// <summary>How much weight the detection carries.</summary>
    public DetectionConfidence DetectionConfidence { get; init; } = DetectionConfidence.Unknown;

    /// <summary>Whether the declared extension is inconsistent with the detected type.</summary>
    public bool ExtensionMismatch { get; init; }

    /// <summary>Creation time in UTC, or <see langword="null"/> when the filesystem did not report one.</summary>
    public DateTime? CreatedUtc { get; init; }

    /// <summary>Last write time in UTC, or <see langword="null"/> when the filesystem did not report one.</summary>
    public DateTime? ModifiedUtc { get; init; }

    /// <summary>Last access time in UTC, or <see langword="null"/> when the filesystem did not report one.</summary>
    public DateTime? AccessedUtc { get; init; }

    /// <summary>The file's attributes rendered as a comma-separated list, e.g. <c>Archive, ReadOnly</c>.</summary>
    public string Attributes { get; init; } = string.Empty;

    /// <summary>Why this entry is incomplete, or <see langword="null"/> when the file was processed fully.</summary>
    public string? Error { get; init; }

    /// <summary>
    /// Set of extensions that are consistent with <see cref="DetectedType"/>. Used by <c>verify</c>
    /// and reporting but not part of the manifest contract, so it is not serialized.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyCollection<string> ValidExtensions { get; init; } = Array.Empty<string>();
}
