namespace Conduit.Triage.Detection;

/// <summary>Confirms that a candidate match really is the type it claims to be.</summary>
/// <param name="header">The leading bytes of the file.</param>
/// <returns><see langword="true"/> to accept the match.</returns>
public delegate bool SignatureValidator(ReadOnlySpan<byte> header);

/// <summary>Narrows a container format down to the format it actually carries.</summary>
/// <param name="header">The leading bytes of the file.</param>
/// <returns>The refined identification.</returns>
public delegate DetectionResult SignatureRefiner(ReadOnlySpan<byte> header);

/// <summary>
/// One entry in the magic-byte table: a byte pattern at a known offset, plus what it means.
/// </summary>
public sealed class FileSignature
{
    /// <summary>Human-readable type name, e.g. <c>Windows PE executable</c>.</summary>
    public required string TypeName { get; init; }

    /// <summary>Canonical extension for the type, e.g. <c>.exe</c>; <see langword="null"/> for container-only entries.</summary>
    public string? Extension { get; init; }

    /// <summary>The bytes that must appear at <see cref="Offset"/>.</summary>
    public required byte[] Magic { get; init; }

    /// <summary>Byte offset at which <see cref="Magic"/> must appear. Not every signature sits at zero.</summary>
    public int Offset { get; init; }

    /// <summary>Confidence to report when this signature matches and no other type does.</summary>
    public required DetectionConfidence Confidence { get; init; }

    /// <summary>Extensions consistent with this type.</summary>
    public IReadOnlyCollection<string> ValidExtensions { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Optional structural check run after the magic matches. Used where the magic alone is not
    /// proof, e.g. <c>MZ</c> only means "PE" when the offset at 0x3C points at <c>PE\0\0</c>.
    /// </summary>
    public SignatureValidator? Validate { get; init; }

    /// <summary>
    /// Optional narrowing step for container formats, e.g. a ZIP that is really a DOCX or a RIFF
    /// that is really a WAV.
    /// </summary>
    public SignatureRefiner? Refine { get; init; }

    /// <summary>Converts the signature into the result reported when it is the only match.</summary>
    /// <returns>The identification this signature stands for.</returns>
    public DetectionResult ToResult() =>
        new(TypeName, Extension, Confidence, ValidExtensions);
}
