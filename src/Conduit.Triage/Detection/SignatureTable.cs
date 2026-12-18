using System.Buffers.Binary;

namespace Conduit.Triage.Detection;

/// <summary>
/// The magic-byte table: every signature this tool knows how to recognise.
/// </summary>
/// <remarks>
/// Signatures are not all anchored at offset zero, so each entry carries its own offset. Entries
/// are plain data wherever possible; the few formats whose leading bytes are not proof on their own
/// (PE, MP3 frame sync, BZip2) carry a structural validator, and container formats carry a refiner.
/// </remarks>
public static class SignatureTable
{
    /// <summary>
    /// How many leading bytes of a file the detector needs.
    /// </summary>
    /// <remarks>
    /// Driven by the deepest signature in the table: ISO 9660's <c>CD001</c> lives at 0x8001. The
    /// snapshot is rounded up to 64 KiB so that ZIP part-name probing has room to find the OOXML
    /// part names in the archive's later local file headers.
    /// </remarks>
    public const int HeaderBytes = 64 * 1024;

    private static readonly string[] ZipFamily = ContainerRefiners.ZipFamilyExtensions;

    /// <summary>Every known signature, in no particular order; the detector evaluates all of them.</summary>
    public static IReadOnlyList<FileSignature> Signatures { get; } =
    [
        // ---------------------------------------------------------------- images
        new FileSignature
        {
            TypeName = "PNG image",
            Extension = ".png",
            Magic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".png", ".apng"],
        },
        new FileSignature
        {
            // Three bytes, but SOI immediately followed by another marker start is not something
            // an unrelated format produces in practice, so this is treated as definitive.
            TypeName = "JPEG image",
            Extension = ".jpg",
            Magic = [0xFF, 0xD8, 0xFF],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".jpg", ".jpeg", ".jpe", ".jfif", ".jif", ".jfi", ".thm"],
        },
        new FileSignature
        {
            TypeName = "GIF image (87a)",
            Extension = ".gif",
            Magic = "GIF87a"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".gif"],
        },
        new FileSignature
        {
            TypeName = "GIF image (89a)",
            Extension = ".gif",
            Magic = "GIF89a"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".gif"],
        },
        new FileSignature
        {
            // Two ASCII letters only; plenty of unrelated data starts "BM".
            TypeName = "BMP image",
            Extension = ".bmp",
            Magic = "BM"u8.ToArray(),
            Confidence = DetectionConfidence.Probable,
            ValidExtensions = [".bmp", ".dib"],
        },
        new FileSignature
        {
            // Shared with most camera RAW formats, which are TIFF derivatives.
            TypeName = "TIFF image (little-endian)",
            Extension = ".tif",
            Magic = [0x49, 0x49, 0x2A, 0x00],
            Confidence = DetectionConfidence.Probable,
            ValidExtensions = [".tif", ".tiff", ".dng", ".nef", ".cr2", ".arw", ".orf", ".rw2", ".pef", ".srw"],
        },
        new FileSignature
        {
            TypeName = "TIFF image (big-endian)",
            Extension = ".tif",
            Magic = [0x4D, 0x4D, 0x00, 0x2A],
            Confidence = DetectionConfidence.Probable,
            ValidExtensions = [".tif", ".tiff", ".dng", ".nef", ".cr2", ".arw", ".orf", ".rw2", ".pef", ".srw"],
        },
        new FileSignature
        {
            // Four bytes, three of which are zero - weak on its own.
            TypeName = "Windows icon",
            Extension = ".ico",
            Magic = [0x00, 0x00, 0x01, 0x00],
            Confidence = DetectionConfidence.Probable,
            ValidExtensions = [".ico"],
        },
        new FileSignature
        {
            TypeName = "Windows cursor",
            Extension = ".cur",
            Magic = [0x00, 0x00, 0x02, 0x00],
            Confidence = DetectionConfidence.Probable,
            ValidExtensions = [".cur"],
        },

        // ------------------------------------------------------------- documents
        new FileSignature
        {
            TypeName = "PDF document",
            Extension = ".pdf",
            Magic = "%PDF-"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".pdf", ".ai"],
        },
        new FileSignature
        {
            TypeName = "Rich Text Format document",
            Extension = ".rtf",
            Magic = "{\\rtf"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".rtf", ".doc"],
        },
        new FileSignature
        {
            // One container for legacy Office documents, MSI packages, Outlook messages and more,
            // so the extension set is correspondingly broad.
            TypeName = "OLE2 compound document",
            Extension = null,
            Magic = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions =
            [
                ".doc", ".dot", ".xls", ".xlt", ".xla", ".ppt", ".pot", ".pps", ".msi", ".msp",
                ".msg", ".vsd", ".pub", ".db", ".wps", ".sou", ".max", ".apr", ".jtd",
            ],
        },

        // -------------------------------------------------------------- archives
        new FileSignature
        {
            TypeName = "ZIP archive",
            Extension = ".zip",
            Magic = [0x50, 0x4B, 0x03, 0x04],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = ZipFamily,
            Refine = ContainerRefiners.RefineZip,
        },
        new FileSignature
        {
            TypeName = "ZIP archive (empty)",
            Extension = ".zip",
            Magic = [0x50, 0x4B, 0x05, 0x06],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = ZipFamily,
        },
        new FileSignature
        {
            TypeName = "ZIP archive (spanned)",
            Extension = ".zip",
            Magic = [0x50, 0x4B, 0x07, 0x08],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = ZipFamily,
        },
        new FileSignature
        {
            TypeName = "GZIP archive",
            Extension = ".gz",
            Magic = [0x1F, 0x8B, 0x08],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".gz", ".tgz", ".gzip", ".svgz", ".emz"],
        },
        new FileSignature
        {
            TypeName = "BZIP2 archive",
            Extension = ".bz2",
            Magic = "BZh"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".bz2", ".tbz2", ".bzip2"],
            // "BZh" alone is three letters; the block-size digit that must follow turns it into a
            // signature worth trusting.
            Validate = static header => header.Length > 3 && header[3] is >= (byte)'1' and <= (byte)'9',
        },
        new FileSignature
        {
            TypeName = "7-Zip archive",
            Extension = ".7z",
            Magic = [0x37, 0x7A, 0xBC, 0xAF, 0x27, 0x1C],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".7z"],
        },
        new FileSignature
        {
            TypeName = "RAR archive (v4)",
            Extension = ".rar",
            Magic = [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x00],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".rar", ".cbr"],
        },
        new FileSignature
        {
            TypeName = "RAR archive (v5)",
            Extension = ".rar",
            Magic = [0x52, 0x61, 0x72, 0x21, 0x1A, 0x07, 0x01, 0x00],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".rar", ".cbr"],
        },
        new FileSignature
        {
            TypeName = "XZ archive",
            Extension = ".xz",
            Magic = [0xFD, 0x37, 0x7A, 0x58, 0x5A, 0x00],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".xz", ".txz"],
        },
        new FileSignature
        {
            TypeName = "Microsoft Cabinet archive",
            Extension = ".cab",
            Magic = "MSCF"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".cab"],
        },

        // ----------------------------------------------------------- executables
        new FileSignature
        {
            TypeName = "Windows PE executable",
            Extension = ".exe",
            Magic = "MZ"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions =
            [
                ".exe", ".dll", ".sys", ".ocx", ".scr", ".cpl", ".drv", ".efi", ".mui", ".ax",
                ".tsp", ".node", ".winmd",
            ],
            Validate = IsPortableExecutable,
        },
        new FileSignature
        {
            // An MZ header with no usable PE pointer: a real DOS binary, or a truncated or
            // deliberately mangled PE. Worth reporting as its own thing rather than as "PE".
            TypeName = "DOS MZ executable",
            Extension = ".exe",
            Magic = "MZ"u8.ToArray(),
            Confidence = DetectionConfidence.Probable,
            ValidExtensions = [".exe", ".com", ".dll", ".sys", ".scr", ".ovl"],
            Validate = static header => !IsPortableExecutable(header),
        },
        new FileSignature
        {
            TypeName = "ELF executable",
            Extension = null,
            Magic = [0x7F, 0x45, 0x4C, 0x46],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".so", ".o", ".elf", ".ko", ".bin", ".axf", ".prx", ".mod"],
        },
        new FileSignature
        {
            TypeName = "Mach-O executable (32-bit, big-endian)",
            Extension = null,
            Magic = [0xFE, 0xED, 0xFA, 0xCE],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".dylib", ".bundle", ".o", ".so"],
        },
        new FileSignature
        {
            TypeName = "Mach-O executable (64-bit, big-endian)",
            Extension = null,
            Magic = [0xFE, 0xED, 0xFA, 0xCF],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".dylib", ".bundle", ".o", ".so"],
        },
        new FileSignature
        {
            TypeName = "Mach-O executable (32-bit, little-endian)",
            Extension = null,
            Magic = [0xCE, 0xFA, 0xED, 0xFE],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".dylib", ".bundle", ".o", ".so"],
        },
        new FileSignature
        {
            TypeName = "Mach-O executable (64-bit, little-endian)",
            Extension = null,
            Magic = [0xCF, 0xFA, 0xED, 0xFE],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".dylib", ".bundle", ".o", ".so"],
        },
        new FileSignature
        {
            // CA FE BA BE is claimed by both the Java class format and Mach-O universal binaries.
            // Both are registered deliberately so that the detector reports Ambiguous instead of
            // silently picking a winner.
            TypeName = "Mach-O universal binary",
            Extension = null,
            Magic = [0xCA, 0xFE, 0xBA, 0xBE],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".dylib", ".bundle", ".o"],
        },
        new FileSignature
        {
            TypeName = "Java class file",
            Extension = ".class",
            Magic = [0xCA, 0xFE, 0xBA, 0xBE],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".class"],
        },

        // ---------------------------------------------------------------- media
        new FileSignature
        {
            TypeName = "MP3 audio (ID3 tag)",
            Extension = ".mp3",
            Magic = "ID3"u8.ToArray(),
            Confidence = DetectionConfidence.Probable,
            ValidExtensions = [".mp3", ".mp2", ".tag", ".aac"],
        },
        new FileSignature
        {
            // A bare frame sync is the weakest signature in the table: eleven set bits plus a few
            // field constraints. Validated hard, and still only ever reported as Probable.
            TypeName = "MP3 audio (frame sync)",
            Extension = ".mp3",
            Magic = [0xFF],
            Confidence = DetectionConfidence.Probable,
            ValidExtensions = [".mp3", ".mp2", ".mp1", ".mpa"],
            Validate = IsMpegAudioFrame,
        },
        new FileSignature
        {
            TypeName = "MPEG-4 / ISO base media",
            Extension = ".mp4",
            Magic = "ftyp"u8.ToArray(),
            Offset = 4,
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".mp4", ".m4v", ".m4a", ".mov", ".3gp", ".heic", ".heif"],
            Refine = ContainerRefiners.RefineIsoBaseMedia,
        },
        new FileSignature
        {
            TypeName = "RIFF container",
            Extension = null,
            Magic = "RIFF"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".wav", ".avi", ".webp", ".riff"],
            Refine = ContainerRefiners.RefineRiff,
        },
        new FileSignature
        {
            TypeName = "EBML document",
            Extension = ".mkv",
            Magic = [0x1A, 0x45, 0xDF, 0xA3],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".mkv", ".mka", ".mks", ".webm"],
            Refine = ContainerRefiners.RefineEbml,
        },

        // ------------------------------------------------------- disk and store
        new FileSignature
        {
            TypeName = "SQLite 3 database",
            Extension = ".sqlite",
            Magic = "SQLite format 3\u0000"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".sqlite", ".sqlite3", ".db", ".db3", ".s3db", ".sl3", ".dat", ".edb", ".sqlitedb"],
        },
        new FileSignature
        {
            TypeName = "ISO 9660 disc image",
            Extension = ".iso",
            Magic = "CD001"u8.ToArray(),
            Offset = 0x8001,
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".iso", ".img", ".udf", ".cdr"],
        },
        new FileSignature
        {
            TypeName = "Hyper-V VHDX disk image",
            Extension = ".vhdx",
            Magic = "vhdxfile"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".vhdx", ".avhdx"],
        },
        new FileSignature
        {
            TypeName = "EnCase EWF evidence file",
            Extension = ".e01",
            Magic = [0x45, 0x56, 0x46, 0x09, 0x0D, 0x0A, 0xFF, 0x00],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".e01", ".ewf", ".s01", ".l01", ".ex01", ".lx01"],
        },

        // -------------------------------------------------------------- Windows
        new FileSignature
        {
            TypeName = "Windows Event Log (EVTX)",
            Extension = ".evtx",
            Magic = "ElfFile\u0000"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".evtx", ".evt"],
        },
        new FileSignature
        {
            TypeName = "Windows shortcut (LNK)",
            Extension = ".lnk",
            Magic = [0x4C, 0x00, 0x00, 0x00, 0x01, 0x14, 0x02, 0x00],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".lnk"],
        },
        new FileSignature
        {
            TypeName = "Windows Prefetch",
            Extension = ".pf",
            Magic = "SCCA"u8.ToArray(),
            Offset = 4,
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".pf"],
        },
        new FileSignature
        {
            // Windows 8 onwards stores prefetch inside an MAM compression container.
            TypeName = "Windows Prefetch (MAM compressed)",
            Extension = ".pf",
            Magic = [0x4D, 0x41, 0x4D, 0x04],
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".pf"],
        },
        new FileSignature
        {
            // Registry hives usually have no extension at all (SYSTEM, SOFTWARE, NTUSER.DAT),
            // which the mismatch rule already treats as "nothing to disagree with".
            TypeName = "Windows registry hive",
            Extension = null,
            Magic = "regf"u8.ToArray(),
            Confidence = DetectionConfidence.Certain,
            ValidExtensions = [".dat", ".hiv", ".hve", ".log", ".sav", ".bak", ".man", ".regtrans-ms"],
        },
    ];

    /// <summary>
    /// Confirms that an <c>MZ</c> header really introduces a Portable Executable.
    /// </summary>
    /// <param name="header">The leading bytes of the file.</param>
    /// <returns><see langword="true"/> when <c>e_lfanew</c> points at a <c>PE\0\0</c> signature.</returns>
    /// <remarks>
    /// Calling every <c>MZ</c> a PE is wrong often enough to matter: DOS stubs, corrupted images
    /// and deliberately malformed droppers all begin that way. The 32-bit value at 0x3C must point
    /// at the real PE signature before the claim is made.
    /// </remarks>
    private static bool IsPortableExecutable(ReadOnlySpan<byte> header)
    {
        const int LfanewOffset = 0x3C;
        if (header.Length < LfanewOffset + 4)
        {
            return false;
        }

        int peOffset = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(LfanewOffset, 4));
        if (peOffset < LfanewOffset + 4 || peOffset > header.Length - 4)
        {
            return false;
        }

        return header.Slice(peOffset, 4).SequenceEqual("PE\u0000\u0000"u8);
    }

    /// <summary>
    /// Checks an MPEG audio frame header for the eleven-bit sync word and legal field values.
    /// </summary>
    /// <param name="header">The leading bytes of the file.</param>
    /// <returns><see langword="true"/> when the first four bytes form a plausible frame header.</returns>
    private static bool IsMpegAudioFrame(ReadOnlySpan<byte> header)
    {
        if (header.Length < 4)
        {
            return false;
        }

        byte b1 = header[1];
        byte b2 = header[2];

        // Remaining three bits of the eleven-bit sync word.
        if ((b1 & 0xE0) != 0xE0)
        {
            return false;
        }

        int version = (b1 >> 3) & 0b11;
        int layer = (b1 >> 1) & 0b11;
        int bitrateIndex = (b2 >> 4) & 0b1111;
        int samplingRate = (b2 >> 2) & 0b11;

        // Values 1 (version), 0 (layer), 0 and 15 (bitrate index) and 3 (sampling rate) are all
        // reserved by the specification and never appear in a real stream.
        return version != 1 && layer != 0 && bitrateIndex is > 0 and < 15 && samplingRate != 3;
    }
}
