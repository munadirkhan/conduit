using System.Text.RegularExpressions;

namespace Conduit.Engine.Execution;

/// <summary>
/// Expands placeholders inside a literal binding.
/// </summary>
/// <remarks>
/// Without this, composing a value from a workflow input and a fixed suffix would need a
/// dedicated "concatenate" step, which is a lot of graph for string handling. Supported
/// tokens are <c>{{input:name}}</c>, <c>{{step:stepId.outputName}}</c>, <c>{{item}}</c>
/// and <c>{{timestamp}}</c>. An unrecognised token is left untouched rather than
/// silently becoming an empty string, so a typo is visible in the generated command
/// instead of producing a subtly wrong path.
/// </remarks>
public static partial class BindingTemplate
{
    public static bool ContainsToken(string value) => value.Contains("{{", StringComparison.Ordinal);

    public static string Expand(
        string value,
        Func<string, string?> inputLookup,
        Func<string, string, string?> stepOutputLookup,
        string? loopItem,
        DateTimeOffset now)
    {
        if (!ContainsToken(value))
        {
            return value;
        }

        return TokenPattern().Replace(value, match =>
        {
            var kind = match.Groups["kind"].Value.ToLowerInvariant();
            var argument = match.Groups["arg"].Value.Trim();

            return kind switch
            {
                "input" => inputLookup(argument) ?? match.Value,
                "item" => loopItem ?? match.Value,
                "timestamp" => now.ToString("yyyyMMdd-HHmmss"),
                "step" => ResolveStep(argument, stepOutputLookup) ?? match.Value,
                _ => match.Value
            };
        });
    }

    private static string? ResolveStep(string argument, Func<string, string, string?> lookup)
    {
        var separator = argument.LastIndexOf('.');
        if (separator <= 0 || separator == argument.Length - 1)
        {
            return null;
        }

        return lookup(argument[..separator], argument[(separator + 1)..]);
    }

    [GeneratedRegex(@"\{\{\s*(?<kind>input|step|item|timestamp)\s*(?::\s*(?<arg>[^}]*?))?\s*\}\}",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();
}
