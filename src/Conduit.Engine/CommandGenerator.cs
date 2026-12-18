using Conduit.Core.Runs;
using Conduit.Core.Tools;

namespace Conduit.Engine;

/// <summary>
/// Turns a tool definition plus a set of already-resolved parameter values into a
/// concrete command line.
/// </summary>
/// <remarks>
/// This is deliberately a pure function over its inputs: it touches no filesystem, no
/// clock and no run state. Everything late-bound has been resolved to a string before it
/// gets here. That is what makes a dry run trustworthy — the commands an operator is
/// shown before approving a run are produced by exactly this code path, not by a
/// separate preview that could drift from what actually executes.
/// </remarks>
public sealed class CommandGenerator
{
    /// <param name="tool">Definition describing the tool's parameters and flag style.</param>
    /// <param name="executablePath">
    /// Path to the binary on the node that will run it. Taken from that node's registered
    /// application rather than from the definition, because the same tool lives at
    /// different paths on different hosts.
    /// </param>
    /// <param name="values">Parameter name to resolved value. Comparison is case-insensitive.</param>
    public CommandLine Generate(
        ToolDefinition tool,
        string executablePath,
        IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(tool);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);
        ArgumentNullException.ThrowIfNull(values);

        var lookup = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
        var args = new List<string>();

        if (!string.IsNullOrWhiteSpace(tool.Verb))
        {
            args.Add(tool.Verb);
        }

        // Options and switches keep the order the tool declares them in, so a generated
        // command is stable across runs and diffable between them.
        foreach (var p in tool.Parameters.Where(p => p.Kind != ParameterKind.Positional))
        {
            if (!TryResolve(tool, p, lookup, out var value))
            {
                continue;
            }

            switch (p.Kind)
            {
                case ParameterKind.Switch:
                    if (IsTruthy(value))
                    {
                        args.Add(p.Flag);
                    }
                    break;

                case ParameterKind.Option:
                    AppendOption(args, tool.ArgumentStyle, p.Flag, value);
                    break;
            }
        }

        foreach (var p in tool.Parameters
                     .Where(p => p.Kind == ParameterKind.Positional)
                     .OrderBy(p => p.Position))
        {
            if (TryResolve(tool, p, lookup, out var value))
            {
                args.Add(value);
            }
        }

        // Anything supplied that the definition does not declare is passed through
        // verbatim. This is the escape hatch for tools whose command line the vendor
        // does not publish: an operator can still drive them, and the step is flagged
        // in the UI as carrying unverified arguments.
        if (lookup.TryGetValue(PassThroughParameter, out var passthrough)
            && !string.IsNullOrWhiteSpace(passthrough))
        {
            args.AddRange(SplitPassThrough(passthrough));
        }

        return new CommandLine { Executable = executablePath, Arguments = args };
    }

    /// <summary>
    /// Reserved parameter name carrying raw arguments appended after everything the
    /// definition knows about.
    /// </summary>
    public const string PassThroughParameter = "__rawArguments";

    private static bool TryResolve(
        ToolDefinition tool,
        ToolParameter p,
        IReadOnlyDictionary<string, string> values,
        out string value)
    {
        if (values.TryGetValue(p.Name, out var supplied) && !string.IsNullOrEmpty(supplied))
        {
            value = supplied;
            return true;
        }

        if (p.Default is { Length: > 0 })
        {
            value = p.Default;
            return true;
        }

        if (p.Required)
        {
            throw new InvalidOperationException(
                $"Tool '{tool.Id}' requires parameter '{p.Name}' but no value was bound. " +
                "This should have been caught by workflow validation before execution.");
        }

        value = string.Empty;
        return false;
    }

    private static void AppendOption(List<string> args, ArgumentStyle style, string flag, string value)
    {
        switch (style)
        {
            case ArgumentStyle.GnuSpaceSeparated:
                args.Add(flag);
                args.Add(value);
                break;

            case ArgumentStyle.GnuEquals:
                args.Add($"{flag}={value}");
                break;

            case ArgumentStyle.WindowsColon:
                args.Add($"{flag}:{value}");
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(style), style, "Unhandled argument style.");
        }
    }

    private static bool IsTruthy(string value) =>
        value.Equals("true", StringComparison.OrdinalIgnoreCase)
        || value.Equals("yes", StringComparison.OrdinalIgnoreCase)
        || value == "1";

    /// <summary>
    /// Splits a raw argument string on whitespace while respecting double quotes, so a
    /// quoted path containing spaces survives as one argument.
    /// </summary>
    private static IEnumerable<string> SplitPassThrough(string raw)
    {
        var current = new System.Text.StringBuilder();
        var inQuotes = false;

        foreach (var ch in raw)
        {
            if (ch == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (char.IsWhiteSpace(ch) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    yield return current.ToString();
                    current.Clear();
                }
            }
            else
            {
                current.Append(ch);
            }
        }

        if (current.Length > 0)
        {
            yield return current.ToString();
        }
    }
}
