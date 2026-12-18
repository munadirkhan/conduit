using System.Collections.Concurrent;
using Conduit.Triage.Detection;
using Conduit.Triage.Hashing;
using Conduit.Triage.Model;

namespace Conduit.Triage.Scanning;

/// <summary>
/// Walks a directory and produces a manifest: one entry per file, with a digest, an identification
/// and the filesystem metadata that survives a copy.
/// </summary>
public static class DirectoryScanner
{
    /// <summary>
    /// Scans a directory tree.
    /// </summary>
    /// <param name="root">Directory to scan; need not be absolute.</param>
    /// <param name="recursive">Whether to descend into subdirectories.</param>
    /// <param name="maxHashBytes">
    /// Files larger than this are recorded without a digest. <see langword="null"/> hashes
    /// everything.
    /// </param>
    /// <param name="cancellationToken">Cancels the scan.</param>
    /// <returns>The completed manifest.</returns>
    public static async Task<ScanManifest> ScanAsync(
        string root,
        bool recursive,
        long? maxHashBytes,
        CancellationToken cancellationToken)
    {
        DateTime startedAtUtc = DateTime.UtcNow;
        string fullRoot = Path.GetFullPath(root);

        ConcurrentQueue<ScanError> errors = new();
        List<string> paths = Enumerate(fullRoot, recursive, errors);

        ConcurrentQueue<FileEntry> entries = new();

        // One in-flight read per core. Triage is dominated by hashing, and letting the thread pool
        // grow without bound here only thrashes the disk queue.
        ParallelOptions parallelOptions = new()
        {
            MaxDegreeOfParallelism = Environment.ProcessorCount,
            CancellationToken = cancellationToken,
        };

        await Parallel.ForEachAsync(
            paths,
            parallelOptions,
            async (path, token) =>
            {
                FileEntry entry = await InspectAsync(path, fullRoot, maxHashBytes, token).ConfigureAwait(false);
                entries.Enqueue(entry);

                if (entry.Error is not null)
                {
                    errors.Enqueue(new ScanError { Path = path, Message = entry.Error });
                }
            }).ConfigureAwait(false);

        // Parallel work completes in arbitrary order; sorting by path makes two scans of an
        // unchanged tree produce identical manifests, which is what lets a diff mean something.
        List<FileEntry> sortedFiles = [.. entries];
        sortedFiles.Sort(static (a, b) => string.CompareOrdinal(a.Path, b.Path));

        List<ScanError> sortedErrors = [.. errors];
        sortedErrors.Sort(static (a, b) => string.CompareOrdinal(a.Path, b.Path));

        int mismatchCount = 0;
        foreach (FileEntry entry in sortedFiles)
        {
            if (entry.ExtensionMismatch)
            {
                mismatchCount++;
            }
        }

        return new ScanManifest
        {
            ScannedAtUtc = startedAtUtc,
            Root = fullRoot,
            Recursive = recursive,
            FileCount = sortedFiles.Count,
            ErrorCount = sortedErrors.Count,
            MismatchCount = mismatchCount,
            Files = sortedFiles,
            Errors = sortedErrors,
        };
    }

    /// <summary>
    /// Inspects one file: metadata, digest and identification.
    /// </summary>
    /// <param name="path">Absolute path of the file.</param>
    /// <param name="root">Scan root, used to compute the relative path.</param>
    /// <param name="maxHashBytes">Size above which hashing is skipped, or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>
    /// A populated entry, or a partial entry carrying <see cref="FileEntry.Error"/> when the file
    /// could not be read. Failures never propagate: one locked file must not end the scan.
    /// </returns>
    public static async Task<FileEntry> InspectAsync(
        string path,
        string root,
        long? maxHashBytes,
        CancellationToken cancellationToken)
    {
        string declaredExtension = Path.GetExtension(path).ToLowerInvariant();
        string relativePath = root.Length == 0 ? Path.GetFileName(path) : Path.GetRelativePath(root, path);

        FileInfo info;
        long size;
        DateTime? created = null;
        DateTime? modified = null;
        DateTime? accessed = null;
        string attributes = string.Empty;

        try
        {
            info = new FileInfo(path);
            size = info.Length;
            created = info.CreationTimeUtc;
            modified = info.LastWriteTimeUtc;
            accessed = info.LastAccessTimeUtc;
            attributes = info.Attributes.ToString();
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            return new FileEntry
            {
                Path = path,
                RelativePath = relativePath,
                DeclaredExtension = declaredExtension,
                Error = Describe(ex),
            };
        }

        bool skipHash = maxHashBytes is not null && size > maxHashBytes.Value;

        try
        {
            FileProbe probe = await FileHasher
                .ReadAsync(path, SignatureTable.HeaderBytes, computeHash: !skipHash, cancellationToken)
                .ConfigureAwait(false);

            DetectionResult detection = TypeDetector.Detect(probe.Header.Span);

            return new FileEntry
            {
                Path = path,
                RelativePath = relativePath,
                SizeBytes = size,
                Sha256 = probe.Sha256,
                SkippedHash = skipHash,
                DeclaredExtension = declaredExtension,
                DetectedType = detection.TypeName,
                DetectedExtension = detection.Extension,
                DetectionConfidence = detection.Confidence,
                ExtensionMismatch = TypeDetector.IsExtensionMismatch(declaredExtension, detection),
                CreatedUtc = created,
                ModifiedUtc = modified,
                AccessedUtc = accessed,
                Attributes = attributes,
                ValidExtensions = detection.ValidExtensions,
                Error = null,
            };
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            // The file exists and we know its metadata; only its contents are out of reach. Keep
            // what we have so the entry still documents that the file was there.
            return new FileEntry
            {
                Path = path,
                RelativePath = relativePath,
                SizeBytes = size,
                Sha256 = null,
                SkippedHash = skipHash,
                DeclaredExtension = declaredExtension,
                DetectionConfidence = DetectionConfidence.Unknown,
                CreatedUtc = created,
                ModifiedUtc = modified,
                AccessedUtc = accessed,
                Attributes = attributes,
                Error = Describe(ex),
            };
        }
    }

    /// <summary>
    /// Reports whether an exception is a per-file problem that the scan should record and step
    /// over, rather than a failure of the tool itself.
    /// </summary>
    /// <param name="exception">The exception raised while touching one file.</param>
    /// <returns><see langword="true"/> when the scan should continue.</returns>
    internal static bool IsRecoverable(Exception exception) =>
        exception is IOException
            or UnauthorizedAccessException
            or System.Security.SecurityException
            or NotSupportedException
            or ArgumentException;

    private static List<string> Enumerate(string root, bool recursive, ConcurrentQueue<ScanError> errors)
    {
        EnumerationOptions options = new()
        {
            // A directory the examiner's account cannot open should cost one skipped subtree, not
            // the whole walk.
            IgnoreInaccessible = true,

            // Explicitly zero: the default skips Hidden and System, and in a forensic context
            // those are precisely the files worth looking at. Nothing is filtered out by attribute.
            AttributesToSkip = 0,

            RecurseSubdirectories = recursive,
            ReturnSpecialDirectories = false,
            MatchType = MatchType.Simple,
        };

        List<string> paths = [];

        try
        {
            foreach (string path in Directory.EnumerateFiles(root, "*", options))
            {
                paths.Add(path);
            }
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            // IgnoreInaccessible handles most of this, but a volume that disappears mid-walk still
            // throws. Keep the files already found and record why the rest are absent.
            errors.Enqueue(new ScanError
            {
                Path = root,
                Message = $"enumeration stopped early: {Describe(ex)}",
            });
        }

        return paths;
    }

    private static string Describe(Exception exception) =>
        $"{exception.GetType().Name}: {exception.Message}";
}
