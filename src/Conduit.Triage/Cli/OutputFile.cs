namespace Conduit.Triage.Cli;

/// <summary>
/// Resolves an <c>--out</c> path and makes sure the directory behind it exists.
/// </summary>
/// <remarks>
/// An examiner naming an output folder has told us where they want the artefact;
/// refusing because the folder has not been created yet is a worse answer than
/// creating it. Doing it here, rather than in each command, also means the failure
/// is reported once, in the tool's own voice, instead of surfacing as a raw
/// <see cref="DirectoryNotFoundException"/> from whichever write happened first.
/// </remarks>
internal static class OutputFile
{
    /// <summary>Full path for <paramref name="outPath"/>, with its directory created.</summary>
    /// <exception cref="UsageException">The directory could not be created.</exception>
    public static string Prepare(string outPath)
    {
        string full = Path.GetFullPath(outPath);
        string? directory = Path.GetDirectoryName(full);

        if (string.IsNullOrEmpty(directory) || Directory.Exists(directory))
        {
            return full;
        }

        try
        {
            Directory.CreateDirectory(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                      or NotSupportedException or ArgumentException)
        {
            throw new UsageException(
                $"could not create the output directory '{directory}' for '--out': {ex.Message}");
        }

        return full;
    }
}
