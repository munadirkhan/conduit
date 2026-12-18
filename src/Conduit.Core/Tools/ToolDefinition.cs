namespace Conduit.Core.Tools;

/// <summary>
/// Describes a command-line tool that Conduit can drive. A tool definition is the
/// contract between a third-party executable and the workflow engine: it declares
/// which parameters may be supplied, how each one is rendered onto the command line,
/// and which outputs downstream steps are allowed to reference.
/// </summary>
public sealed record ToolDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>Executable to invoke. Resolved against PATH unless rooted.</summary>
    public required string Executable { get; init; }

    public string Description { get; init; } = string.Empty;

    /// <summary>
    /// How options are written onto the command line. Forensic tooling is not consistent
    /// here: Magnet RESPONSE documents <c>/output:&lt;path&gt;</c> while most cross-platform
    /// tools take <c>--output &lt;path&gt;</c>. Holding the style per tool is what keeps the
    /// command generator generic instead of hardcoding one vendor's convention.
    /// </summary>
    public ArgumentStyle ArgumentStyle { get; init; } = ArgumentStyle.GnuSpaceSeparated;

    /// <summary>
    /// Set when the vendor does not publish this tool's command-line interface. Conduit
    /// will still drive it, but only with arguments an operator supplies explicitly, and
    /// the UI marks the step as unverified.
    /// </summary>
    public bool ArgumentsUndocumented { get; init; }

    /// <summary>Vendor or origin, shown in run details for tool-validation purposes.</summary>
    public string Vendor { get; init; } = string.Empty;

    /// <summary>Link to the published CLI reference this definition was written from.</summary>
    public string ReferenceUrl { get; init; } = string.Empty;

    /// <summary>
    /// Sub-command emitted before any parameters, e.g. the "scan" in
    /// <c>conduit-triage scan --path C:\evidence</c>. Empty when the tool has no verbs.
    /// </summary>
    public string Verb { get; init; } = string.Empty;

    /// <summary>
    /// Exit codes that mean the tool did its job. Defaults to 0 alone.
    /// </summary>
    /// <remarks>
    /// Forensic tools routinely distinguish "ran fine and found nothing" from "ran fine
    /// and found something", and encode the difference in the exit code. A triage scan
    /// that returns 1 because it detected a renamed executable has succeeded; treating
    /// every non-zero code as a failure would abandon the workflow at precisely the
    /// moment it found what it was looking for.
    /// </remarks>
    public IReadOnlyList<int> SuccessExitCodes { get; init; } = [0];

    public bool IsSuccessExitCode(int exitCode) => SuccessExitCodes.Contains(exitCode);

    public IReadOnlyList<ToolParameter> Parameters { get; init; } = [];
    public IReadOnlyList<ToolOutput> Outputs { get; init; } = [];

    public ToolParameter? FindParameter(string name) =>
        Parameters.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    public ToolOutput? FindOutput(string name) =>
        Outputs.FirstOrDefault(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase));
}

/// <summary>The convention a tool uses to join an option flag to its value.</summary>
public enum ArgumentStyle
{
    /// <summary>Flag and value as two separate arguments: <c>--output C:\out</c>.</summary>
    GnuSpaceSeparated,

    /// <summary>Flag and value joined by '=' in one argument: <c>--output=C:\out</c>.</summary>
    GnuEquals,

    /// <summary>Flag and value joined by ':' in one argument: <c>/output:C:\out</c>.</summary>
    WindowsColon
}

/// <summary>How a parameter's value is rendered onto the command line.</summary>
public enum ParameterKind
{
    /// <summary>Flag followed by a value: <c>--path C:\evidence</c>.</summary>
    Option,

    /// <summary>Presence-only switch: <c>--recursive</c>. Emitted when the bound value is true.</summary>
    Switch,

    /// <summary>Bare value with no flag, ordered by <see cref="ToolParameter.Position"/>.</summary>
    Positional
}

public enum ParameterType
{
    String,
    Integer,
    Boolean,
    Path
}

public sealed record ToolParameter
{
    public required string Name { get; init; }

    /// <summary>The literal flag text, e.g. <c>--path</c>. Ignored for positionals.</summary>
    public string Flag { get; init; } = string.Empty;

    public ParameterKind Kind { get; init; } = ParameterKind.Option;
    public ParameterType Type { get; init; } = ParameterType.String;
    public bool Required { get; init; }
    public string? Default { get; init; }
    public int Position { get; init; }
    public string Description { get; init; } = string.Empty;
}

/// <summary>Where an output value is read from once the process exits.</summary>
public enum OutputSource
{
    /// <summary>Parse stdout as JSON and read <see cref="ToolOutput.Path"/>.</summary>
    StdoutJson,

    /// <summary>Read stdout verbatim as a single string.</summary>
    StdoutText,

    /// <summary>Parse a JSON file written by the tool and read <see cref="ToolOutput.Path"/>.</summary>
    JsonFile,

    /// <summary>The value of a parameter supplied to this step, echoed back as an output.</summary>
    ParameterEcho
}

public enum OutputType
{
    Scalar,

    /// <summary>A collection. Only collection outputs may be iterated by a ForEach step.</summary>
    Collection
}

public sealed record ToolOutput
{
    public required string Name { get; init; }
    public OutputSource Source { get; init; } = OutputSource.StdoutJson;
    public OutputType Type { get; init; } = OutputType.Scalar;

    /// <summary>
    /// For JSON sources, a dotted path into the document (<c>files.path</c> projects the
    /// <c>path</c> member of every element of the <c>files</c> array). For
    /// <see cref="OutputSource.ParameterEcho"/>, the parameter name. Unused otherwise.
    /// </summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>For <see cref="OutputSource.JsonFile"/>, the parameter holding the file path.</summary>
    public string FileParameter { get; init; } = string.Empty;

    public string Description { get; init; } = string.Empty;
}
