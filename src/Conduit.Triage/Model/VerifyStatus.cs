using System.Text.Json.Serialization;

namespace Conduit.Triage.Model;

/// <summary>
/// Outcome of re-hashing one file recorded in a manifest.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<VerifyStatus>))]
public enum VerifyStatus
{
    /// <summary>The file is present and its digest matches the manifest.</summary>
    Ok,

    /// <summary>The file is present but its digest differs from the manifest.</summary>
    HashMismatch,

    /// <summary>The file recorded in the manifest no longer exists.</summary>
    Missing,

    /// <summary>The file is present but could not be read, so it could not be verified.</summary>
    Unreadable,

    /// <summary>The manifest holds no digest for this file, so there is nothing to compare.</summary>
    NotHashed,
}
