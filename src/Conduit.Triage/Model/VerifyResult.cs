namespace Conduit.Triage.Model;

/// <summary>
/// The verification outcome for one file from a manifest.
/// </summary>
public sealed class VerifyResult
{
    /// <summary>Absolute path of the file as recorded in the manifest.</summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>What re-hashing found.</summary>
    public VerifyStatus Status { get; init; }

    /// <summary>The digest recorded in the manifest, or <see langword="null"/> when none was recorded.</summary>
    public string? ExpectedSha256 { get; init; }

    /// <summary>The digest computed now, or <see langword="null"/> when the file could not be hashed.</summary>
    public string? ActualSha256 { get; init; }

    /// <summary>Size recorded in the manifest.</summary>
    public long ExpectedSizeBytes { get; init; }

    /// <summary>Size observed now, or <see langword="null"/> when the file could not be stat'ed.</summary>
    public long? ActualSizeBytes { get; init; }

    /// <summary>Why verification failed, or <see langword="null"/> when it did not.</summary>
    public string? Message { get; init; }
}
