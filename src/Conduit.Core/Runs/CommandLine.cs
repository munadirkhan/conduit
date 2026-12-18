using System.Text;

namespace Conduit.Core.Runs;

/// <summary>
/// A fully resolved process invocation: an executable plus an ordered argument vector.
/// </summary>
/// <remarks>
/// Arguments are held as a list rather than a single string on purpose. When the command
/// is actually run they are handed to <c>ProcessStartInfo.ArgumentList</c>, which performs
/// its own escaping, so no quoting is applied on that path and a path containing a space
/// or a quote cannot split into two arguments. <see cref="ToDisplayString"/> exists only
/// to show an operator what will run and to give them something they can paste into a
/// shell; it is never the value passed to the process.
/// </remarks>
public sealed record CommandLine
{
    public required string Executable { get; init; }
    public required IReadOnlyList<string> Arguments { get; init; }

    /// <summary>
    /// Renders the invocation using Windows command-line quoting rules, matching the
    /// algorithm the C runtime uses to split <c>lpCommandLine</c> back into argv.
    /// </summary>
    public string ToDisplayString()
    {
        var sb = new StringBuilder();
        AppendQuoted(sb, Executable);
        foreach (var arg in Arguments)
        {
            sb.Append(' ');
            AppendQuoted(sb, arg);
        }
        return sb.ToString();
    }

    public override string ToString() => ToDisplayString();

    private static void AppendQuoted(StringBuilder sb, string argument)
    {
        // An argument only needs quoting when it is empty or contains a character the
        // parser treats as a separator.
        if (argument.Length > 0 && argument.AsSpan().IndexOfAny(" \t\n\v\"") < 0)
        {
            sb.Append(argument);
            return;
        }

        sb.Append('"');
        for (var i = 0; i < argument.Length; i++)
        {
            var backslashes = 0;
            while (i < argument.Length && argument[i] == '\\')
            {
                backslashes++;
                i++;
            }

            if (i == argument.Length)
            {
                // Trailing backslashes precede the closing quote, so each must be doubled
                // to stop the quote being escaped away.
                sb.Append('\\', backslashes * 2);
                break;
            }

            if (argument[i] == '"')
            {
                sb.Append('\\', backslashes * 2 + 1);
                sb.Append('"');
            }
            else
            {
                sb.Append('\\', backslashes);
                sb.Append(argument[i]);
            }
        }
        sb.Append('"');
    }
}
