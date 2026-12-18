namespace Conduit.Triage.Detection;

/// <summary>
/// Identifies a file's type from its leading bytes and decides whether its name agrees.
/// </summary>
public static class TypeDetector
{
    /// <summary>
    /// Matches a file's header against every signature in the table.
    /// </summary>
    /// <param name="header">The leading bytes of the file, up to <see cref="SignatureTable.HeaderBytes"/>.</param>
    /// <returns>
    /// The single matching identification, an <see cref="DetectionConfidence.Ambiguous"/> result
    /// when unrelated types claim the same bytes, or <see cref="DetectionResult.Unknown"/>.
    /// </returns>
    public static DetectionResult Detect(ReadOnlySpan<byte> header)
    {
        if (header.IsEmpty)
        {
            return DetectionResult.Unknown;
        }

        List<DetectionResult> matches = [];

        foreach (FileSignature signature in SignatureTable.Signatures)
        {
            if (!MatchesMagic(header, signature))
            {
                continue;
            }

            if (signature.Validate is not null && !signature.Validate(header))
            {
                continue;
            }

            matches.Add(signature.Refine is not null ? signature.Refine(header) : signature.ToResult());
        }

        return matches.Count switch
        {
            0 => DetectionResult.Unknown,
            1 => matches[0],
            _ => Combine(matches),
        };
    }

    /// <summary>
    /// Decides whether a file's name disagrees with what its contents say it is.
    /// </summary>
    /// <param name="declaredExtension">The extension on disk, lowercased, including the dot; empty when there is none.</param>
    /// <param name="detection">What the signature table concluded.</param>
    /// <returns><see langword="true"/> only when the contents positively contradict the name.</returns>
    /// <remarks>
    /// Deliberately conservative. A false positive sends an examiner chasing a file that is exactly
    /// what it says it is, which costs more than a quiet miss. So: a file with no extension cannot
    /// disagree with anything, an unidentified file proves nothing, and a name is accepted whenever
    /// it appears anywhere in the detected type's set of legitimate extensions - which is why a
    /// <c>.jpeg</c> detected as JPEG and a <c>.docx</c> detected as a plain ZIP both pass.
    /// </remarks>
    public static bool IsExtensionMismatch(string declaredExtension, DetectionResult detection)
    {
        if (string.IsNullOrEmpty(declaredExtension))
        {
            return false;
        }

        if (detection.Confidence == DetectionConfidence.Unknown || detection.TypeName is null)
        {
            return false;
        }

        foreach (string candidate in detection.ValidExtensions)
        {
            if (string.Equals(candidate, declaredExtension, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesMagic(ReadOnlySpan<byte> header, FileSignature signature)
    {
        byte[] magic = signature.Magic;
        int end = signature.Offset + magic.Length;

        return end <= header.Length && header.Slice(signature.Offset, magic.Length).SequenceEqual(magic);
    }

    /// <summary>
    /// Folds several simultaneous matches into one ambiguous result whose extension set is the
    /// union of the candidates', so that a name matching any candidate is still not a mismatch.
    /// </summary>
    private static DetectionResult Combine(List<DetectionResult> matches)
    {
        // Two refiners can legitimately reach the same conclusion; only genuinely different
        // answers make a file ambiguous.
        List<string> names = [];
        HashSet<string> extensions = new(StringComparer.OrdinalIgnoreCase);
        DetectionResult? first = null;

        foreach (DetectionResult match in matches)
        {
            string name = match.TypeName ?? "unknown";
            if (!names.Contains(name, StringComparer.Ordinal))
            {
                names.Add(name);
                first ??= match;
            }

            foreach (string extension in match.ValidExtensions)
            {
                extensions.Add(extension);
            }
        }

        if (names.Count == 1 && first is not null)
        {
            return first;
        }

        names.Sort(StringComparer.Ordinal);

        return new DetectionResult(
            string.Join(" or ", names),
            null,
            DetectionConfidence.Ambiguous,
            extensions.ToArray());
    }
}
