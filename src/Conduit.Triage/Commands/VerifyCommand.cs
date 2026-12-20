using System.Collections.Concurrent;
using System.Text.Json;
using Conduit.Triage.Cli;
using Conduit.Triage.Detection;
using Conduit.Triage.Hashing;
using Conduit.Triage.Model;

namespace Conduit.Triage.Commands;

/// <summary>
/// The <c>verify</c> command: re-hash the files a manifest records and report anything that moved.
/// </summary>
/// <remarks>
/// This is the chain-of-custody check. It answers one question - is the evidence still bit-for-bit
/// what it was when the manifest was written - and it answers it in the exit code so an
/// orchestrator can halt a workflow on the spot.
/// </remarks>
public static class VerifyCommand
{
    private static readonly OptionSpec[] Options =
    [
        new OptionSpec("--manifest", TakesValue: true, Required: true, "<file.json>", "Manifest to verify."),
        new OptionSpec("--out", TakesValue: true, Required: false, "<file.json>", "Write a verification report here."),
    ];

    /// <summary>Runs the command.</summary>
    /// <param name="args">Arguments that followed the command name.</param>
    /// <param name="cancellationToken">Cancels verification.</param>
    /// <returns>
    /// <see cref="ExitCode.Findings"/> when any digest differs, any file is missing, or any file
    /// could no longer be read - an unreadable file is a failed verification, not a passed one -
    /// otherwise <see cref="ExitCode.Success"/>.
    /// </returns>
    public static async Task<ExitCode> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        if (ArgParser.WantsHelp(args))
        {
            Console.WriteLine(HelpText.Verify);
            return ExitCode.Success;
        }

        ParsedArguments parsed = ArgParser.Parse("verify", args, Options);

        string manifestPath = parsed.GetValue("--manifest");
        ScanManifest manifest = await ManifestReader.ReadAsync(manifestPath, cancellationToken).ConfigureAwait(false);

        ConcurrentQueue<VerifyResult> results = new();

        ParallelOptions parallelOptions = new()
        {
            MaxDegreeOfParallelism = Environment.ProcessorCount,
            CancellationToken = cancellationToken,
        };

        await Parallel.ForEachAsync(
            manifest.Files,
            parallelOptions,
            async (entry, token) => results.Enqueue(await VerifyOneAsync(entry, token).ConfigureAwait(false)))
            .ConfigureAwait(false);

        List<VerifyResult> sorted = [.. results];
        sorted.Sort(static (a, b) => string.CompareOrdinal(a.Path, b.Path));

        int ok = 0, mismatched = 0, missing = 0, unreadable = 0, notHashed = 0;
        foreach (VerifyResult result in sorted)
        {
            switch (result.Status)
            {
                case VerifyStatus.Ok: ok++; break;
                case VerifyStatus.HashMismatch: mismatched++; break;
                case VerifyStatus.Missing: missing++; break;
                case VerifyStatus.Unreadable: unreadable++; break;
                default: notHashed++; break;
            }
        }

        VerifyReport report = new()
        {
            VerifiedAtUtc = DateTime.UtcNow,
            Manifest = Path.GetFullPath(manifestPath),
            Root = manifest.Root,
            ScannedAtUtc = manifest.ScannedAtUtc,
            FileCount = sorted.Count,
            OkCount = ok,
            HashMismatchCount = mismatched,
            MissingCount = missing,
            UnreadableCount = unreadable,
            NotHashedCount = notHashed,
            Results = sorted,
        };

        if (parsed.TryGetValue("--out", out string outPath))
        {
            await using FileStream stream = File.Create(OutputFile.Prepare(outPath));
            await JsonSerializer
                .SerializeAsync(stream, report, TriageJsonContext.Default.VerifyReport, cancellationToken)
                .ConfigureAwait(false);
        }

        bool failed = mismatched > 0 || missing > 0 || unreadable > 0;

        Console.WriteLine("conduit-triage verify");
        Console.WriteLine($"  manifest        : {report.Manifest}");
        Console.WriteLine($"  root            : {report.Root}");
        Console.WriteLine($"  scanned (UTC)   : {report.ScannedAtUtc:O}");
        Console.WriteLine($"  files           : {report.FileCount}");
        Console.WriteLine($"  verified ok     : {ok}");
        Console.WriteLine($"  hash mismatches : {mismatched}");
        Console.WriteLine($"  missing         : {missing}");
        Console.WriteLine($"  unreadable      : {unreadable}");
        Console.WriteLine($"  not hashed      : {notHashed}");
        Console.WriteLine($"  result          : {(failed ? "FAILED" : "PASSED")}");

        if (failed)
        {
            foreach (VerifyResult result in sorted)
            {
                if (result.Status is VerifyStatus.Ok or VerifyStatus.NotHashed)
                {
                    continue;
                }

                Console.WriteLine($"  {result.Status,-13} : {result.Path}");
                if (result.Status == VerifyStatus.HashMismatch)
                {
                    Console.WriteLine($"      expected    : {result.ExpectedSha256}");
                    Console.WriteLine($"      actual      : {result.ActualSha256}");
                }
                else if (result.Message is not null)
                {
                    Console.WriteLine($"      reason      : {result.Message}");
                }
            }
        }

        return failed ? ExitCode.Findings : ExitCode.Success;
    }

    private static async Task<VerifyResult> VerifyOneAsync(FileEntry entry, CancellationToken cancellationToken)
    {
        if (!File.Exists(entry.Path))
        {
            return new VerifyResult
            {
                Path = entry.Path,
                Status = VerifyStatus.Missing,
                ExpectedSha256 = entry.Sha256,
                ExpectedSizeBytes = entry.SizeBytes,
                Message = "the file recorded in the manifest no longer exists",
            };
        }

        if (entry.Sha256 is null)
        {
            // The scan never hashed this file, so there is nothing to compare. Reported, counted,
            // but not a finding: it was already known to be unhashed when the manifest was made.
            return new VerifyResult
            {
                Path = entry.Path,
                Status = VerifyStatus.NotHashed,
                ExpectedSizeBytes = entry.SizeBytes,
                ActualSizeBytes = TryGetLength(entry.Path),
                Message = entry.SkippedHash
                    ? "skipped during the scan: over the size limit"
                    : "the manifest records no digest for this file",
            };
        }

        try
        {
            FileProbe probe = await FileHasher
                .ReadAsync(entry.Path, SignatureTable.HeaderBytes, computeHash: true, cancellationToken)
                .ConfigureAwait(false);

            bool matches = string.Equals(probe.Sha256, entry.Sha256, StringComparison.OrdinalIgnoreCase);

            return new VerifyResult
            {
                Path = entry.Path,
                Status = matches ? VerifyStatus.Ok : VerifyStatus.HashMismatch,
                ExpectedSha256 = entry.Sha256,
                ActualSha256 = probe.Sha256,
                ExpectedSizeBytes = entry.SizeBytes,
                ActualSizeBytes = TryGetLength(entry.Path),
                Message = matches ? null : "the file's contents have changed since the scan",
            };
        }
        catch (Exception ex) when (Scanning.DirectoryScanner.IsRecoverable(ex))
        {
            return new VerifyResult
            {
                Path = entry.Path,
                Status = VerifyStatus.Unreadable,
                ExpectedSha256 = entry.Sha256,
                ExpectedSizeBytes = entry.SizeBytes,
                ActualSizeBytes = TryGetLength(entry.Path),
                Message = $"{ex.GetType().Name}: {ex.Message}",
            };
        }
    }

    private static long? TryGetLength(string path)
    {
        try
        {
            return new FileInfo(path).Length;
        }
        catch (Exception ex) when (Scanning.DirectoryScanner.IsRecoverable(ex))
        {
            return null;
        }
    }
}
