namespace Conduit.Triage.Cli;

/// <summary>
/// A small hand-rolled command-line parser.
/// </summary>
/// <remarks>
/// Deliberately not System.CommandLine: that package's API is still changing between previews, and
/// this tool's flag names and exit codes are a contract with an external orchestrator. A parser of
/// a hundred lines that we own cannot break that contract during a package upgrade.
/// </remarks>
public static class ArgParser
{
    /// <summary>Reports whether the argument list asks for help.</summary>
    /// <param name="args">The raw arguments for a command.</param>
    /// <returns><see langword="true"/> when <c>--help</c> or <c>-h</c> appears anywhere in the list.</returns>
    public static bool WantsHelp(IReadOnlyList<string> args)
    {
        for (int i = 0; i < args.Count; i++)
        {
            if (IsHelpFlag(args[i]))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reports whether a single token is a help flag.</summary>
    /// <param name="token">One command-line token.</param>
    /// <returns><see langword="true"/> for <c>--help</c> and <c>-h</c>.</returns>
    public static bool IsHelpFlag(string token) =>
        string.Equals(token, "--help", StringComparison.Ordinal) ||
        string.Equals(token, "-h", StringComparison.Ordinal);

    /// <summary>
    /// Parses one command's arguments against its option specifications.
    /// </summary>
    /// <param name="command">Command name, used only in error messages.</param>
    /// <param name="args">The raw arguments that followed the command name.</param>
    /// <param name="specs">The options the command accepts.</param>
    /// <returns>The parsed values and switches.</returns>
    /// <exception cref="UsageException">
    /// An unknown flag, a positional argument, a repeated flag, a value-taking flag with no value,
    /// or a missing required option.
    /// </exception>
    public static ParsedArguments Parse(string command, IReadOnlyList<string> args, IReadOnlyList<OptionSpec> specs)
    {
        Dictionary<string, OptionSpec> known = new(StringComparer.Ordinal);
        foreach (OptionSpec spec in specs)
        {
            known[spec.Name] = spec;
        }

        Dictionary<string, string> values = new(StringComparer.Ordinal);
        HashSet<string> switches = new(StringComparer.Ordinal);

        for (int i = 0; i < args.Count; i++)
        {
            string token = args[i];

            if (!token.StartsWith("--", StringComparison.Ordinal))
            {
                throw new UsageException(
                    $"'{command}' takes options only; '{token}' is not an option. Options begin with '--'.");
            }

            // Accept the --flag=value spelling as well as --flag value. Splitting on the first '='
            // only, because Windows paths and JSON values may legitimately contain more of them.
            string name = token;
            string? inlineValue = null;
            int equals = token.IndexOf('=', StringComparison.Ordinal);
            if (equals > 2)
            {
                name = token[..equals];
                inlineValue = token[(equals + 1)..];
            }

            if (!known.TryGetValue(name, out OptionSpec? spec))
            {
                throw new UsageException(
                    $"unknown option '{name}' for command '{command}'. Run 'conduit-triage {command} --help' for the accepted options.");
            }

            if (values.ContainsKey(name) || switches.Contains(name))
            {
                throw new UsageException($"option '{name}' was given more than once.");
            }

            if (!spec.TakesValue)
            {
                if (inlineValue is not null)
                {
                    throw new UsageException($"option '{name}' is a switch and takes no value.");
                }

                switches.Add(name);
                continue;
            }

            if (inlineValue is not null)
            {
                if (inlineValue.Length == 0)
                {
                    throw new UsageException($"option '{name}' expects a value, but an empty one was given.");
                }

                values[name] = inlineValue;
                continue;
            }

            // A following token that itself looks like an option is treated as a missing value
            // rather than consumed, so that 'scan --path --out x.json' is reported honestly.
            if (i + 1 >= args.Count || args[i + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new UsageException($"option '{name}' expects a value, e.g. '{name} {spec.ValuePlaceholder}'.");
            }

            values[name] = args[++i];
        }

        foreach (OptionSpec spec in specs)
        {
            if (spec.Required && !values.ContainsKey(spec.Name) && !switches.Contains(spec.Name))
            {
                throw new UsageException($"command '{command}' requires option '{spec.Name} {spec.ValuePlaceholder}'.");
            }
        }

        return new ParsedArguments(values, switches);
    }
}
