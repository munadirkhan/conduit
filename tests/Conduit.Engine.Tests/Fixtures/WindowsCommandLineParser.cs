using System.Text;

namespace Conduit.Engine.Tests.Fixtures;

/// <summary>
/// Splits a command-line string back into an argument vector using the Windows C runtime
/// rules, so a rendered command can be round-tripped in a test.
/// </summary>
/// <remarks>
/// Implements the documented rules: a run of 2n backslashes before a quote collapses to n
/// backslashes and the quote toggles quoting; 2n+1 backslashes before a quote collapse to
/// n backslashes and a literal quote; backslashes not followed by a quote are literal.
/// The CommandLineToArgvW <c>""</c>-inside-quotes special case is not implemented because
/// the renderer under test escapes quotes as <c>\"</c> and never emits it.
/// </remarks>
internal static class WindowsCommandLineParser
{
    public static IReadOnlyList<string> Parse(string commandLine)
    {
        var args = new List<string>();
        var current = new StringBuilder();
        var started = false;
        var inQuotes = false;

        for (var i = 0; i < commandLine.Length; i++)
        {
            var c = commandLine[i];

            if (c == '\\')
            {
                var backslashes = 0;
                while (i < commandLine.Length && commandLine[i] == '\\')
                {
                    backslashes++;
                    i++;
                }

                started = true;

                if (i < commandLine.Length && commandLine[i] == '"')
                {
                    current.Append('\\', backslashes / 2);
                    if (backslashes % 2 == 1)
                    {
                        current.Append('"');
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }

                    // The for-loop's increment steps past the quote we just consumed.
                    continue;
                }

                current.Append('\\', backslashes);

                // Step back so the loop's increment lands on the non-backslash character.
                i--;
                continue;
            }

            if (c == '"')
            {
                inQuotes = !inQuotes;
                started = true;
                continue;
            }

            if (!inQuotes && (c == ' ' || c == '\t'))
            {
                if (started)
                {
                    args.Add(current.ToString());
                    current.Clear();
                    started = false;
                }
                continue;
            }

            current.Append(c);
            started = true;
        }

        if (started)
        {
            args.Add(current.ToString());
        }

        return args;
    }
}
