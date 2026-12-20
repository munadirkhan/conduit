using System.Globalization;
using System.Text.Json;
using Conduit.Triage.Cli;
using Conduit.Triage.Model;
using Conduit.Triage.Scanning;

namespace Conduit.Triage.Commands;

/// <summary>
/// The <c>scan</c> command: walk a directory, hash and identify every file, write a JSON manifest.
/// </summary>
public static class ScanCommand
{
    private static readonly OptionSpec[] Options =
    [
        new OptionSpec("--path", TakesValue: true, Required: true, "<dir>", "Directory to scan."),
        new OptionSpec("--out", TakesValue: true, Required: true, "<file.json>", "Manifest to write."),
        new OptionSpec("--recursive", TakesValue: false, Required: false, "", "Descend into subdirectories."),
        new OptionSpec("--max-size-mb", TakesValue: true, Required: false, "<n>", "Skip hashing files larger than n MiB."),
    ];

    /// <summary>Runs the command.</summary>
    /// <param name="args">Arguments that followed the command name.</param>
    /// <param name="cancellationToken">Cancels the scan.</param>
    /// <returns>
    /// <see cref="ExitCode.Findings"/> when any extension mismatch was found, otherwise
    /// <see cref="ExitCode.Success"/>. Per-file errors are recorded in the manifest and do not
    /// change the exit code; only findings do.
    /// </returns>
    public static async Task<ExitCode> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        if (ArgParser.WantsHelp(args))
        {
            Console.WriteLine(HelpText.Scan);
            return ExitCode.Success;
        }

        ParsedArguments parsed = ArgParser.Parse("scan", args, Options);

        string path = parsed.GetValue("--path");
        string outPath = parsed.GetValue("--out");
        bool recursive = parsed.HasSwitch("--recursive");
        long? maxHashBytes = ParseMaxSize(parsed);

        if (!Directory.Exists(path))
        {
            throw new UsageException($"option '--path' must name an existing directory; '{path}' was not found.");
        }

        string fullRoot = Path.GetFullPath(path);
        string fullOut = OutputFile.Prepare(outPath);

        // Writing into the tree under examination would alter the evidence and, on a recursive
        // scan, race the walk that is reading it.
        if (IsInside(fullOut, fullRoot))
        {
            throw new UsageException(
                $"refusing to write the manifest inside the directory being scanned ('{fullOut}' is under '{fullRoot}'). Choose an --out path outside the evidence tree.");
        }

        ScanManifest manifest = await DirectoryScanner
            .ScanAsync(fullRoot, recursive, maxHashBytes, cancellationToken)
            .ConfigureAwait(false);

        await using (FileStream stream = File.Create(fullOut))
        {
            await JsonSerializer
                .SerializeAsync(stream, manifest, TriageJsonContext.Default.ScanManifest, cancellationToken)
                .ConfigureAwait(false);
        }

        int skipped = 0;
        foreach (FileEntry entry in manifest.Files)
        {
            if (entry.SkippedHash)
            {
                skipped++;
            }
        }

        Console.WriteLine("conduit-triage scan");
        Console.WriteLine($"  root            : {manifest.Root}");
        Console.WriteLine($"  recursive       : {(manifest.Recursive ? "yes" : "no")}");
        Console.WriteLine($"  files           : {manifest.FileCount}");
        Console.WriteLine($"  hashed          : {manifest.FileCount - skipped}");
        Console.WriteLine($"  skipped (size)  : {skipped}");
        Console.WriteLine($"  ext mismatches  : {manifest.MismatchCount}");
        Console.WriteLine($"  errors          : {manifest.ErrorCount}");
        Console.WriteLine($"  manifest        : {fullOut}");

        return manifest.MismatchCount > 0 ? ExitCode.Findings : ExitCode.Success;
    }

    private static long? ParseMaxSize(ParsedArguments parsed)
    {
        if (!parsed.TryGetValue("--max-size-mb", out string raw))
        {
            return null;
        }

        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double megabytes) ||
            double.IsNaN(megabytes) ||
            double.IsInfinity(megabytes) ||
            megabytes < 0)
        {
            throw new UsageException($"option '--max-size-mb' expects a non-negative number, but got '{raw}'.");
        }

        return (long)(megabytes * 1024 * 1024);
    }

    private static bool IsInside(string candidate, string directory)
    {
        string normalized = directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                            Path.DirectorySeparatorChar;

        return candidate.StartsWith(normalized, StringComparison.OrdinalIgnoreCase);
    }
}
