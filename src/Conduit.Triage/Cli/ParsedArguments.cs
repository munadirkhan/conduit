namespace Conduit.Triage.Cli;

/// <summary>
/// The result of parsing one command's arguments: the values supplied for value-taking options and
/// the set of switches that were present.
/// </summary>
public sealed class ParsedArguments
{
    private readonly Dictionary<string, string> _values;
    private readonly HashSet<string> _switches;

    /// <summary>Creates a parsed argument set.</summary>
    /// <param name="values">Values keyed by flag name, including the leading <c>--</c>.</param>
    /// <param name="switches">Flag names of the switches that were present.</param>
    public ParsedArguments(Dictionary<string, string> values, HashSet<string> switches)
    {
        _values = values;
        _switches = switches;
    }

    /// <summary>Returns the value of a required option.</summary>
    /// <param name="name">Flag name including the leading <c>--</c>.</param>
    /// <returns>The value supplied on the command line.</returns>
    /// <exception cref="UsageException">The option was not supplied.</exception>
    public string GetValue(string name) =>
        _values.TryGetValue(name, out string? value)
            ? value
            : throw new UsageException($"required option '{name}' was not supplied.");

    /// <summary>Attempts to read the value of an optional option.</summary>
    /// <param name="name">Flag name including the leading <c>--</c>.</param>
    /// <param name="value">Receives the value when the option was supplied.</param>
    /// <returns><see langword="true"/> when the option was supplied.</returns>
    public bool TryGetValue(string name, out string value)
    {
        if (_values.TryGetValue(name, out string? found))
        {
            value = found;
            return true;
        }

        value = string.Empty;
        return false;
    }

    /// <summary>Returns the value of an optional option, or <paramref name="fallback"/> when it was absent.</summary>
    /// <param name="name">Flag name including the leading <c>--</c>.</param>
    /// <param name="fallback">Value to use when the option was not supplied.</param>
    /// <returns>The supplied value, or <paramref name="fallback"/>.</returns>
    public string GetValueOrDefault(string name, string fallback) =>
        _values.TryGetValue(name, out string? value) ? value : fallback;

    /// <summary>Reports whether a switch was present on the command line.</summary>
    /// <param name="name">Flag name including the leading <c>--</c>.</param>
    /// <returns><see langword="true"/> when the switch was present.</returns>
    public bool HasSwitch(string name) => _switches.Contains(name);
}
