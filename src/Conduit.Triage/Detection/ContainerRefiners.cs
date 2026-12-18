using System.Buffers.Binary;
using System.Text;

namespace Conduit.Triage.Detection;

/// <summary>
/// Narrowing steps for container formats whose leading bytes identify the wrapper rather than the
/// payload: ZIP, RIFF, ISO base media and EBML.
/// </summary>
internal static class ContainerRefiners
{
    /// <summary>Extensions that are all legitimate spellings of a ZIP container.</summary>
    /// <remarks>
    /// Every ZIP-derived type shares this set. A <c>.docx</c> that only identifies as a plain ZIP
    /// (because its first archive member was not recognisable) must not be reported as a mismatch,
    /// and neither must a genuine OOXML package that someone renamed to <c>.zip</c>. Over-reporting
    /// here would bury the real findings.
    /// </remarks>
    internal static readonly string[] ZipFamilyExtensions =
    [
        ".zip", ".zipx", ".jar", ".war", ".ear", ".apk", ".aar", ".xpi", ".crx", ".vsix", ".nupkg",
        ".whl", ".epub", ".kmz", ".3mf", ".odt", ".ods", ".odp", ".odg", ".odf", ".otp", ".ott",
        ".docx", ".docm", ".dotx", ".dotm", ".xlsx", ".xlsm", ".xltx", ".xltm", ".pptx", ".pptm",
        ".potx", ".ppsx",
    ];

    /// <summary>
    /// Identifies what a ZIP archive actually carries by reading the name of its first local file
    /// header, and for OOXML packages by looking for the part names further into the header.
    /// </summary>
    /// <param name="header">The leading bytes of the file.</param>
    /// <returns>The narrowed identification.</returns>
    internal static DetectionResult RefineZip(ReadOnlySpan<byte> header)
    {
        // Local file header layout: signature(4) version(2) flags(2) method(2) time(2) date(2)
        // crc32(4) compressedSize(4) uncompressedSize(4) nameLength(2)@26 extraLength(2)@28 name@30
        const int NameOffset = 30;
        if (header.Length < NameOffset)
        {
            return PlainZip();
        }

        int nameLength = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(26, 2));
        int extraLength = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(28, 2));
        if (nameLength is <= 0 or > 1024 || NameOffset + nameLength > header.Length)
        {
            return PlainZip();
        }

        string firstEntry = Encoding.ASCII.GetString(header.Slice(NameOffset, nameLength));

        // OpenDocument and EPUB both store an uncompressed "mimetype" member first, which names
        // the payload outright - the cheapest and most reliable discriminator available.
        if (string.Equals(firstEntry, "mimetype", StringComparison.Ordinal))
        {
            int mimeOffset = NameOffset + nameLength + extraLength;
            int mimeLength = (int)Math.Min(
                BinaryPrimitives.ReadUInt32LittleEndian(header.Slice(22, 4)),
                256u);
            if (mimeLength > 0 && mimeOffset + mimeLength <= header.Length)
            {
                string mime = Encoding.ASCII.GetString(header.Slice(mimeOffset, mimeLength));
                DetectionResult? byMime = FromOpenDocumentMime(mime);
                if (byMime is not null)
                {
                    return byMime;
                }
            }
        }

        if (firstEntry.StartsWith("word/", StringComparison.Ordinal))
        {
            return Ooxml("Office Open XML word processing document", ".docx");
        }

        if (firstEntry.StartsWith("xl/", StringComparison.Ordinal))
        {
            return Ooxml("Office Open XML spreadsheet", ".xlsx");
        }

        if (firstEntry.StartsWith("ppt/", StringComparison.Ordinal))
        {
            return Ooxml("Office Open XML presentation", ".pptx");
        }

        if (string.Equals(firstEntry, "[Content_Types].xml", StringComparison.Ordinal))
        {
            // Office writes the content-types part first, which is identical across all three
            // formats, so fall back to looking for the format-specific part name. Later local file
            // headers are plain text in the stream, so a substring search over the header snapshot
            // finds them for any document that is not enormous.
            if (header.IndexOf("word/document.xml"u8) >= 0)
            {
                return Ooxml("Office Open XML word processing document", ".docx");
            }

            if (header.IndexOf("xl/workbook.xml"u8) >= 0)
            {
                return Ooxml("Office Open XML spreadsheet", ".xlsx");
            }

            if (header.IndexOf("ppt/presentation.xml"u8) >= 0)
            {
                return Ooxml("Office Open XML presentation", ".pptx");
            }

            return Ooxml("Office Open XML package", null);
        }

        if (firstEntry.StartsWith("META-INF/", StringComparison.Ordinal))
        {
            return new DetectionResult(
                "Java archive",
                ".jar",
                DetectionConfidence.Probable,
                ZipFamilyExtensions);
        }

        return PlainZip();
    }

    /// <summary>
    /// Identifies a RIFF container from its four-character form type at offset 8.
    /// </summary>
    /// <param name="header">The leading bytes of the file.</param>
    /// <returns>The narrowed identification.</returns>
    internal static DetectionResult RefineRiff(ReadOnlySpan<byte> header)
    {
        if (header.Length < 12)
        {
            return new DetectionResult("RIFF container", null, DetectionConfidence.Probable, [".riff"]);
        }

        ReadOnlySpan<byte> form = header.Slice(8, 4);

        if (form.SequenceEqual("WEBP"u8))
        {
            return new DetectionResult("WebP image", ".webp", DetectionConfidence.Certain, [".webp"]);
        }

        if (form.SequenceEqual("AVI "u8))
        {
            return new DetectionResult("AVI video", ".avi", DetectionConfidence.Certain, [".avi"]);
        }

        if (form.SequenceEqual("WAVE"u8))
        {
            return new DetectionResult("WAV audio", ".wav", DetectionConfidence.Certain, [".wav", ".wave"]);
        }

        return new DetectionResult("RIFF container", null, DetectionConfidence.Probable, [".riff", ".avi", ".wav", ".webp"]);
    }

    /// <summary>
    /// Identifies an ISO base media file from the major brand that follows the <c>ftyp</c> box type.
    /// </summary>
    /// <param name="header">The leading bytes of the file.</param>
    /// <returns>The narrowed identification.</returns>
    internal static DetectionResult RefineIsoBaseMedia(ReadOnlySpan<byte> header)
    {
        if (header.Length < 12)
        {
            return Mp4();
        }

        ReadOnlySpan<byte> brand = header.Slice(8, 4);

        if (brand.SequenceEqual("heic"u8) || brand.SequenceEqual("heix"u8) || brand.SequenceEqual("heim"u8) ||
            brand.SequenceEqual("heis"u8) || brand.SequenceEqual("hevc"u8) || brand.SequenceEqual("hevx"u8) ||
            brand.SequenceEqual("hevm"u8) || brand.SequenceEqual("hevs"u8) || brand.SequenceEqual("mif1"u8) ||
            brand.SequenceEqual("msf1"u8))
        {
            return new DetectionResult("HEIF/HEIC image", ".heic", DetectionConfidence.Certain, [".heic", ".heif", ".hif"]);
        }

        if (brand.SequenceEqual("qt  "u8))
        {
            return new DetectionResult("QuickTime movie", ".mov", DetectionConfidence.Certain, [".mov", ".qt"]);
        }

        if (brand.SequenceEqual("M4A "u8) || brand.SequenceEqual("M4B "u8))
        {
            return new DetectionResult("MPEG-4 audio", ".m4a", DetectionConfidence.Certain, [".m4a", ".m4b", ".mp4"]);
        }

        if (brand.SequenceEqual("M4V "u8) || brand.SequenceEqual("M4VP"u8))
        {
            return new DetectionResult("MPEG-4 video", ".m4v", DetectionConfidence.Certain, [".m4v", ".mp4"]);
        }

        if (brand.StartsWith("3g"u8))
        {
            return new DetectionResult("3GPP media", ".3gp", DetectionConfidence.Certain, [".3gp", ".3g2", ".mp4"]);
        }

        if (brand.SequenceEqual("crx "u8))
        {
            return new DetectionResult("Canon RAW 3 image", ".cr3", DetectionConfidence.Certain, [".cr3"]);
        }

        return Mp4();
    }

    /// <summary>
    /// Distinguishes WebM from generic Matroska by looking for the DocType string that follows the
    /// EBML header.
    /// </summary>
    /// <param name="header">The leading bytes of the file.</param>
    /// <returns>The narrowed identification.</returns>
    internal static DetectionResult RefineEbml(ReadOnlySpan<byte> header)
    {
        // The DocType element sits within the first few dozen bytes; bound the search so an
        // unrelated occurrence deep in the stream cannot change the answer.
        ReadOnlySpan<byte> window = header[..Math.Min(header.Length, 128)];

        if (window.IndexOf("webm"u8) >= 0)
        {
            return new DetectionResult("WebM video", ".webm", DetectionConfidence.Certain, [".webm", ".mkv"]);
        }

        if (window.IndexOf("matroska"u8) >= 0)
        {
            return new DetectionResult("Matroska media", ".mkv", DetectionConfidence.Certain, [".mkv", ".mka", ".mks", ".webm"]);
        }

        return new DetectionResult("EBML document", null, DetectionConfidence.Probable, [".mkv", ".mka", ".mks", ".webm"]);
    }

    private static DetectionResult PlainZip() =>
        new("ZIP archive", ".zip", DetectionConfidence.Certain, ZipFamilyExtensions);

    private static DetectionResult Ooxml(string typeName, string? extension) =>
        new(typeName, extension, DetectionConfidence.Certain, ZipFamilyExtensions);

    private static DetectionResult Mp4() =>
        new("MPEG-4 / ISO base media", ".mp4", DetectionConfidence.Certain, [".mp4", ".m4v", ".m4a", ".mov", ".3gp"]);

    private static DetectionResult? FromOpenDocumentMime(string mime)
    {
        if (mime.StartsWith("application/epub+zip", StringComparison.Ordinal))
        {
            return new DetectionResult("EPUB publication", ".epub", DetectionConfidence.Certain, ZipFamilyExtensions);
        }

        if (!mime.StartsWith("application/vnd.oasis.opendocument.", StringComparison.Ordinal))
        {
            return null;
        }

        string kind = mime["application/vnd.oasis.opendocument.".Length..];

        string? extension = kind switch
        {
            var k when k.StartsWith("text", StringComparison.Ordinal) => ".odt",
            var k when k.StartsWith("spreadsheet", StringComparison.Ordinal) => ".ods",
            var k when k.StartsWith("presentation", StringComparison.Ordinal) => ".odp",
            var k when k.StartsWith("graphics", StringComparison.Ordinal) => ".odg",
            _ => null,
        };

        return new DetectionResult(
            "OpenDocument " + (extension is null ? "document" : kind),
            extension,
            DetectionConfidence.Certain,
            ZipFamilyExtensions);
    }
}
