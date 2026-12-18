namespace Conduit.Triage.Cli;

/// <summary>
/// Static help text for the tool and each of its commands.
/// </summary>
public static class HelpText
{
    /// <summary>Help shown for <c>conduit-triage --help</c> and when no command is given.</summary>
    public const string Global = """
        conduit-triage 1.0.0 - digital-forensics file triage

        Usage:
          conduit-triage <command> [options]

        Commands:
          scan        Walk a directory, hash and identify every file, write a JSON manifest.
          identify    Identify a single file and print its JSON entry.
          verify      Re-hash the files in a manifest and report any that changed or vanished.
          report      Render a manifest as Markdown or CSV.

        Global options:
          --help, -h  Show this help, or a command's help when given after a command.
          --version   Print the tool version.

        Exit codes:
          0  completed, nothing notable
          1  completed, findings exist (extension mismatches, hash differences, missing files)
          2  usage error (bad or missing arguments)
          3  I/O or runtime error
        """;

    /// <summary>Help shown for <c>conduit-triage scan --help</c>.</summary>
    public const string Scan = """
        Usage:
          conduit-triage scan --path <dir> --out <file.json> [--recursive] [--max-size-mb <n>]

        Walks a directory, computes a SHA-256 for every file, identifies each file from its leading
        bytes and writes a JSON manifest.

        Options:
          --path <dir>        Directory to scan. Required.
          --out <file.json>   Manifest to write. Required. Must be outside --path.
          --recursive         Descend into subdirectories.
          --max-size-mb <n>   Files larger than n MiB are recorded with "sha256": null and
                              "skippedHash": true. Default: no limit, everything is hashed.

        Hidden and system files are always included: in a forensic context those are the
        interesting ones.

        Exit code 1 when any file's declared extension disagrees with its detected type.
        """;

    /// <summary>Help shown for <c>conduit-triage identify --help</c>.</summary>
    public const string Identify = """
        Usage:
          conduit-triage identify --file <path>

        Identifies a single file and prints one JSON file entry to stdout.

        Options:
          --file <path>   File to identify. Required.
        """;

    /// <summary>Help shown for <c>conduit-triage verify --help</c>.</summary>
    public const string Verify = """
        Usage:
          conduit-triage verify --manifest <file.json> [--out <file.json>]

        Re-hashes every file recorded in a manifest and compares the result against the recorded
        digest. This is the chain-of-custody check.

        Options:
          --manifest <file.json>   Manifest produced by 'scan'. Required.
          --out <file.json>        Write a machine-readable verification report here. Optional.

        Exit code 1 when any digest differs, any file has gone missing, or any file could no longer
        be read.
        """;

    /// <summary>Help shown for <c>conduit-triage report --help</c>.</summary>
    public const string Report = """
        Usage:
          conduit-triage report --input <file.json> --out <file> [--format md|csv]

        Renders a manifest as a human-readable document.

        Options:
          --input <file.json>   Manifest produced by 'scan'. Required.
          --out <file>          Document to write. Required.
          --format md|csv       Output format. Default: md.
        """;
}
