using System.Buffers;
using System.Security.Cryptography;

namespace Conduit.Triage.Hashing;

/// <summary>
/// Reads evidence files: streams a SHA-256 digest and captures the leading bytes needed for type
/// detection, in a single pass and at constant memory.
/// </summary>
public static class FileHasher
{
    /// <summary>
    /// I/O chunk size. Large enough that a multi-gigabyte file is not death by syscall, small
    /// enough that <see cref="Environment.ProcessorCount"/> of these in flight stays modest and
    /// each buffer is served from the array pool rather than the large object heap.
    /// </summary>
    private const int BufferSize = 64 * 1024;

    /// <summary>
    /// Opens a file read-only and reads it once, hashing as it goes.
    /// </summary>
    /// <param name="path">Absolute path of the file.</param>
    /// <param name="headerBytes">How many leading bytes to retain for type detection.</param>
    /// <param name="computeHash">
    /// When <see langword="false"/>, reading stops once the header snapshot is full and no digest
    /// is produced. This is the <c>--max-size-mb</c> path.
    /// </param>
    /// <param name="cancellationToken">Cancels a long read when the operator presses Ctrl+C.</param>
    /// <returns>The digest, when requested, and the header snapshot.</returns>
    /// <remarks>
    /// <para>
    /// The file is never read into memory whole: a pooled <see cref="BufferSize"/> buffer is fed to
    /// an <see cref="IncrementalHash"/>, so a 10 GB image costs the same memory as a 10 KB one.
    /// </para>
    /// <para>
    /// The share mode is <c>ReadWrite | Delete</c> so that files another process holds open - an
    /// active log, a mounted database, a file queued for deletion - can still be read instead of
    /// turning into a sharing violation and a hole in the manifest.
    /// </para>
    /// <para>
    /// Nothing is ever written to the evidence. Note that opening a file for reading can still
    /// update its last-accessed timestamp: <see cref="FileOptions"/> offers no way to suppress
    /// that, and the Win32 flag that would (<c>FILE_FLAG_BACKUP_SEMANTICS</c> with an explicit
    /// <c>SetFileTime</c> of -1) is not exposed by <see cref="FileStream"/>. Real acquisition runs
    /// behind a hardware or software write blocker; this tool is for triage of an already-acquired
    /// copy, and the caveat belongs in the examiner's notes.
    /// </para>
    /// </remarks>
    public static async Task<FileProbe> ReadAsync(
        string path,
        int headerBytes,
        bool computeHash,
        CancellationToken cancellationToken)
    {
        FileStreamOptions options = new()
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            // Buffering is done here against a pooled array; a second layer inside FileStream would
            // only copy the same bytes twice.
            BufferSize = 0,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
        };

        await using FileStream stream = new(path, options);

        // A tree of a million small files should not cost a million 64 KiB arrays, so the snapshot
        // is never larger than the file itself.
        int headerCapacity = (int)Math.Clamp(stream.Length, 0, headerBytes);
        byte[] header = new byte[headerCapacity];
        int headerFilled = 0;

        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(BufferSize);

        try
        {
            while (true)
            {
                int read = await stream.ReadAsync(buffer.AsMemory(0, BufferSize), cancellationToken)
                    .ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                if (headerFilled < headerCapacity)
                {
                    int copy = Math.Min(read, headerCapacity - headerFilled);
                    buffer.AsSpan(0, copy).CopyTo(header.AsSpan(headerFilled));
                    headerFilled += copy;
                }

                if (!computeHash)
                {
                    // Hashing was waived, so stop as soon as detection has what it needs rather
                    // than reading the rest of a multi-gigabyte file for nothing.
                    if (headerFilled >= headerCapacity)
                    {
                        break;
                    }

                    continue;
                }

                hash.AppendData(buffer, 0, read);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        string? digest = computeHash ? Convert.ToHexStringLower(hash.GetHashAndReset()) : null;

        return new FileProbe(digest, header.AsMemory(0, headerFilled));
    }
}
