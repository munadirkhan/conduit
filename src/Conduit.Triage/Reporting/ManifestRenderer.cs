using System.Globalization;
using System.Text;
using Conduit.Triage.Model;

namespace Conduit.Triage.Reporting;

/// <summary>
/// Renders a scan manifest as a document a person can read.
/// </summary>
public static class ManifestRenderer
{
    /// <summary>
    /// Renders a manifest as Markdown: a summary, the findings first, then the full inventory.
    /// </summary>
    /// <param name="manifest">The manifest to render.</param>
    /// <returns>The Markdown document.</returns>
    public static string ToMarkdown(ScanManifest manifest)
    {
        StringBuilder text = new();

        text.Append("# File triage report\n\n");
        text.Append("| | |\n|---|---|\n");
        Row(text, "Tool", $"{manifest.Tool} {manifest.ToolVersion}");
        Row(text, "Root", manifest.Root);
        Row(text, "Scanned (UTC)", Timestamp(manifest.ScannedAtUtc));
        Row(text, "Recursive", manifest.Recursive ? "yes" : "no");
        Row(text, "Files", manifest.FileCount.ToString(CultureInfo.InvariantCulture));
        Row(text, "Extension mismatches", manifest.MismatchCount.ToString(CultureInfo.InvariantCulture));
        Row(text, "Errors", manifest.ErrorCount.ToString(CultureInfo.InvariantCulture));
        text.Append('\n');

        // Mismatches lead: they are the reason anyone runs this.
        text.Append("## Extension mismatches\n\n");
        if (manifest.MismatchCount == 0)
        {
            text.Append("None.\n\n");
        }
        else
        {
            text.Append("| Path | Declared | Detected type | Expected | Confidence |\n");
            text.Append("|---|---|---|---|---|\n");
            foreach (FileEntry entry in manifest.Files)
            {
                if (!entry.ExtensionMismatch)
                {
                    continue;
                }

                text.Append(CultureInfo.InvariantCulture, $"| `{Escape(entry.RelativePath)}` ");
                text.Append(CultureInfo.InvariantCulture, $"| `{Escape(Display(entry.DeclaredExtension))}` ");
                text.Append(CultureInfo.InvariantCulture, $"| {Escape(entry.DetectedType ?? "unknown")} ");
                text.Append(CultureInfo.InvariantCulture, $"| `{Escape(Display(entry.DetectedExtension))}` ");
                text.Append(CultureInfo.InvariantCulture, $"| {entry.DetectionConfidence} |\n");
            }

            text.Append('\n');
        }

        text.Append("## Files\n\n");
        text.Append("| Path | Size | SHA-256 | Declared | Detected type | Confidence | Mismatch |\n");
        text.Append("|---|---:|---|---|---|---|---|\n");
        foreach (FileEntry entry in manifest.Files)
        {
            text.Append(CultureInfo.InvariantCulture, $"| `{Escape(entry.RelativePath)}` ");
            text.Append(CultureInfo.InvariantCulture, $"| {entry.SizeBytes} ");
            text.Append(CultureInfo.InvariantCulture, $"| `{Digest(entry)}` ");
            text.Append(CultureInfo.InvariantCulture, $"| `{Escape(Display(entry.DeclaredExtension))}` ");
            text.Append(CultureInfo.InvariantCulture, $"| {Escape(entry.DetectedType ?? "unknown")} ");
            text.Append(CultureInfo.InvariantCulture, $"| {entry.DetectionConfidence} ");
            text.Append(entry.ExtensionMismatch ? "| **yes** |\n" : "| no |\n");
        }

        text.Append('\n');

        text.Append("## Errors\n\n");
        if (manifest.Errors.Count == 0)
        {
            text.Append("None.\n");
        }
        else
        {
            text.Append("| Path | Message |\n|---|---|\n");
            foreach (ScanError error in manifest.Errors)
            {
                text.Append(CultureInfo.InvariantCulture, $"| `{Escape(error.Path)}` | {Escape(error.Message)} |\n");
            }
        }

        return text.ToString();
    }

    /// <summary>
    /// Renders a manifest as CSV, one row per file, with a header row.
    /// </summary>
    /// <param name="manifest">The manifest to render.</param>
    /// <returns>The CSV document, using CRLF line endings as the format expects.</returns>
    public static string ToCsv(ScanManifest manifest)
    {
        StringBuilder text = new();

        text.Append(
            "path,relativePath,sizeBytes,sha256,skippedHash,declaredExtension,detectedType," +
            "detectedExtension,detectionConfidence,extensionMismatch,createdUtc,modifiedUtc," +
            "accessedUtc,attributes,error\r\n");

        foreach (FileEntry entry in manifest.Files)
        {
            string[] fields =
            [
                entry.Path,
                entry.RelativePath,
                entry.SizeBytes.ToString(CultureInfo.InvariantCulture),
                entry.Sha256 ?? string.Empty,
                entry.SkippedHash ? "true" : "false",
                entry.DeclaredExtension,
                entry.DetectedType ?? string.Empty,
                entry.DetectedExtension ?? string.Empty,
                entry.DetectionConfidence.ToString(),
                entry.ExtensionMismatch ? "true" : "false",
                Timestamp(entry.CreatedUtc),
                Timestamp(entry.ModifiedUtc),
                Timestamp(entry.AccessedUtc),
                entry.Attributes,
                entry.Error ?? string.Empty,
            ];

            for (int i = 0; i < fields.Length; i++)
            {
                if (i > 0)
                {
                    text.Append(',');
                }

                text.Append(Quote(fields[i]));
            }

            text.Append("\r\n");
        }

        return text.ToString();
    }

    private static void Row(StringBuilder text, string label, string value) =>
        text.Append(CultureInfo.InvariantCulture, $"| {label} | {Escape(value)} |\n");

    private static string Digest(FileEntry entry) =>
        entry.Sha256 ?? (entry.SkippedHash ? "(skipped: over size limit)" : "(unavailable)");

    private static string Display(string? extension) =>
        string.IsNullOrEmpty(extension) ? "(none)" : extension;

    private static string Timestamp(DateTime? value) =>
        value is null ? string.Empty : value.Value.ToString("O", CultureInfo.InvariantCulture);

    /// <summary>Neutralises the few characters that would otherwise break a Markdown table cell.</summary>
    private static string Escape(string value) =>
        value.Replace("|", "\\|", StringComparison.Ordinal)
             .Replace("\r", " ", StringComparison.Ordinal)
             .Replace("\n", " ", StringComparison.Ordinal);

    /// <summary>Applies RFC 4180 quoting, which matters because evidence paths do contain commas.</summary>
    private static string Quote(string value)
    {
        if (value.AsSpan().IndexOfAny(",\"\r\n") < 0)
        {
            return value;
        }

        return string.Concat("\"", value.Replace("\"", "\"\"", StringComparison.Ordinal), "\"");
    }
}
