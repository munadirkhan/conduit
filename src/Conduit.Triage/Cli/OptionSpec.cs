namespace Conduit.Triage.Cli;

/// <summary>
/// Declares one option accepted by a command.
/// </summary>
/// <param name="Name">The flag as written on the command line, including the leading <c>--</c>.</param>
/// <param name="TakesValue"><see langword="true"/> for <c>--flag value</c>; <see langword="false"/> for a bare switch.</param>
/// <param name="Required">Whether the command refuses to run without this option.</param>
/// <param name="ValuePlaceholder">Placeholder shown in help text, e.g. <c>&lt;dir&gt;</c>.</param>
/// <param name="Description">One-line description shown in help text.</param>
public sealed record OptionSpec(
    string Name,
    bool TakesValue,
    bool Required,
    string ValuePlaceholder,
    string Description);
