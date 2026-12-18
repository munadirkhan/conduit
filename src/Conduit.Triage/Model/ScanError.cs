namespace Conduit.Triage.Model;

/// <summary>
/// One file (or directory) that could not be processed during a scan.
/// </summary>
/// <remarks>
/// Errors are recorded rather than thrown: a locked page file or a directory the examiner's account
/// cannot read must not abort the triage of the rest of the exhibit.
/// </remarks>
public sealed class ScanError
{
    /// <summary>Absolute path of the item that failed.</summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>Human-readable reason, taken from the underlying exception.</summary>
    public string Message { get; init; } = string.Empty;
}
