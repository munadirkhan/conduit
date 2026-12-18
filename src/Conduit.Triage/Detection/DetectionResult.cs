namespace Conduit.Triage.Detection;

/// <summary>
/// What the signature table concluded about a file's contents.
/// </summary>
/// <param name="TypeName">Human-readable type name, or <see langword="null"/> when unidentified.</param>
/// <param name="Extension">Canonical extension for the type, or <see langword="null"/> when unidentified or ambiguous.</param>
/// <param name="Confidence">How much weight the identification carries.</param>
/// <param name="ValidExtensions">
/// Every extension that is consistent with the identification. A JPEG is equally happy as
/// <c>.jpg</c> or <c>.jpeg</c>, and a ZIP container is equally happy as <c>.zip</c> or
/// <c>.docx</c>; this set is what keeps those from being reported as mismatches.
/// </param>
public sealed record DetectionResult(
    string? TypeName,
    string? Extension,
    DetectionConfidence Confidence,
    IReadOnlyCollection<string> ValidExtensions)
{
    /// <summary>The result for a file whose contents match no known signature.</summary>
    public static DetectionResult Unknown { get; } =
        new(null, null, DetectionConfidence.Unknown, Array.Empty<string>());
}
