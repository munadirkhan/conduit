using System.Text.Json;
using Conduit.Core.Tools;

namespace Conduit.Engine;

/// <summary>
/// Reads named values out of what a tool left behind, so a later step can bind to them.
/// </summary>
public sealed class OutputExtractor
{
    /// <summary>
    /// Resolves one declared output to zero or more strings. A scalar output yields at
    /// most one; a collection output yields the projected elements and is what a ForEach
    /// step fans out over.
    /// </summary>
    public IReadOnlyList<string> Extract(
        ToolOutput output,
        string stdout,
        Func<string, string?> parameterLookup,
        Func<string, string?> fileReader)
    {
        ArgumentNullException.ThrowIfNull(output);

        switch (output.Source)
        {
            case OutputSource.StdoutText:
                return string.IsNullOrWhiteSpace(stdout) ? [] : [stdout.Trim()];

            case OutputSource.ParameterEcho:
                var echoed = parameterLookup(output.Path);
                return echoed is null ? [] : [echoed];

            case OutputSource.StdoutJson:
                return ExtractJson(stdout, output.Path);

            case OutputSource.JsonFile:
                var path = parameterLookup(output.FileParameter);
                if (string.IsNullOrWhiteSpace(path))
                {
                    return [];
                }
                var content = fileReader(path);
                return string.IsNullOrWhiteSpace(content) ? [] : ExtractJson(content, output.Path);

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(output), output.Source, "Unhandled output source.");
        }
    }

    /// <summary>
    /// Walks a dotted path through a JSON document. Crossing an array projects the
    /// remainder of the path over every element and flattens the result, so
    /// <c>files.path</c> against <c>{"files":[{"path":"a"},{"path":"b"}]}</c> yields
    /// <c>["a","b"]</c>.
    /// </summary>
    public IReadOnlyList<string> ExtractJson(string json, string path)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            // A tool that was expected to emit JSON and did not is a failure of that
            // step, not of extraction. Returning empty lets the executor report the
            // unresolved binding against the step that actually misbehaved.
            return [];
        }

        using (doc)
        {
            var results = new List<string>();
            Walk(doc.RootElement, path.Split('.', StringSplitOptions.RemoveEmptyEntries), 0, results);
            return results;
        }
    }

    private static void Walk(JsonElement element, string[] segments, int index, List<string> results)
    {
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                Walk(item, segments, index, results);
            }
            return;
        }

        if (index >= segments.Length)
        {
            var value = Stringify(element);
            if (value is not null)
            {
                results.Add(value);
            }
            return;
        }

        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(segments[index], out var child))
        {
            Walk(child, segments, index + 1, results);
        }
    }

    private static string? Stringify(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => element.GetString(),
        JsonValueKind.Number => element.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => element.GetRawText()
    };
}
