using System.Text.Json;
using Conduit.Triage.Cli;

namespace Conduit.Triage.Model;

/// <summary>
/// Loads a manifest from disk, turning a malformed or foreign document into a usage error rather
/// than a stack trace.
/// </summary>
public static class ManifestReader
{
    /// <summary>Reads and deserializes a manifest.</summary>
    /// <param name="path">Path to a manifest produced by <c>scan</c>.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The manifest.</returns>
    /// <exception cref="UsageException">The file is absent, is not JSON, or is not a manifest.</exception>
    public static async Task<ScanManifest> ReadAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            throw new UsageException($"manifest '{path}' was not found.");
        }

        ScanManifest? manifest;

        try
        {
            await using FileStream stream = File.OpenRead(path);
            manifest = await JsonSerializer
                .DeserializeAsync(stream, TriageJsonContext.Default.ScanManifest, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (JsonException ex)
        {
            throw new UsageException($"manifest '{path}' is not valid JSON: {ex.Message}");
        }

        if (manifest is null)
        {
            throw new UsageException($"manifest '{path}' is empty.");
        }

        return manifest;
    }
}
