using Conduit.Core.Tools;

namespace Conduit.Engine.Tests.Fixtures;

/// <summary>
/// Small factories for <see cref="ToolDefinition"/> values, so tests describe only the
/// part of a tool they actually care about.
/// </summary>
internal static class TestTools
{
    public const string ScannerId = "scanner";
    public const string ReporterId = "reporter";
    public const string StrictId = "strict";
    public const string DefaultedId = "defaulted";
    public const string UndocumentedId = "undocumented";

    public static ToolParameter Option(
        string name,
        string flag,
        bool required = false,
        string? defaultValue = null) =>
        new()
        {
            Name = name,
            Flag = flag,
            Kind = ParameterKind.Option,
            Required = required,
            Default = defaultValue
        };

    public static ToolParameter Switch(string name, string flag) =>
        new() { Name = name, Flag = flag, Kind = ParameterKind.Switch };

    public static ToolParameter Positional(
        string name,
        int position,
        bool required = false,
        string? defaultValue = null) =>
        new()
        {
            Name = name,
            Kind = ParameterKind.Positional,
            Position = position,
            Required = required,
            Default = defaultValue
        };

    public static ToolOutput Output(
        string name,
        OutputType type = OutputType.Scalar,
        OutputSource source = OutputSource.StdoutJson,
        string path = "",
        string fileParameter = "") =>
        new()
        {
            Name = name,
            Type = type,
            Source = source,
            Path = path,
            FileParameter = fileParameter
        };

    /// <summary>A minimal tool: no verb, GNU space-separated options, no outputs.</summary>
    public static ToolDefinition Tool(string id, params ToolParameter[] parameters) =>
        new()
        {
            Id = id,
            Name = id,
            Executable = id + ".exe",
            Parameters = parameters
        };

    /// <summary>Produces a collection output ("files") and a scalar one ("count").</summary>
    public static ToolDefinition Scanner { get; } = new()
    {
        Id = ScannerId,
        Name = "Scanner",
        Executable = "scan.exe",
        Parameters =
        [
            Option("path", "--path"),
            Switch("recursive", "--recursive")
        ],
        Outputs =
        [
            Output("files", OutputType.Collection, path: "files.path"),
            Output("count", OutputType.Scalar, path: "count")
        ]
    };

    public static ToolDefinition Reporter { get; } = new()
    {
        Id = ReporterId,
        Name = "Reporter",
        Executable = "report.exe",
        Parameters =
        [
            Option("input", "--input"),
            Option("title", "--title")
        ],
        Outputs = [Output("report")]
    };

    /// <summary>Has a required parameter with no default, so an unbound step is an error.</summary>
    public static ToolDefinition Strict { get; } = new()
    {
        Id = StrictId,
        Name = "Strict",
        Executable = "strict.exe",
        Parameters = [Option("path", "--path", required: true)]
    };

    /// <summary>Required parameter, but with a default, so leaving it unbound is fine.</summary>
    public static ToolDefinition Defaulted { get; } = new()
    {
        Id = DefaultedId,
        Name = "Defaulted",
        Executable = "defaulted.exe",
        Parameters = [Option("path", "--path", required: true, defaultValue: @"C:\default")]
    };

    public static ToolDefinition Undocumented { get; } = new()
    {
        Id = UndocumentedId,
        Name = "Undocumented",
        Executable = "mystery.exe",
        ArgumentsUndocumented = true
    };

    public static IReadOnlyDictionary<string, ToolDefinition> Registry(params ToolDefinition[] tools) =>
        tools.ToDictionary(t => t.Id, StringComparer.Ordinal);

    /// <summary>Every named fixture above, ready to hand to the validator.</summary>
    public static IReadOnlyDictionary<string, ToolDefinition> AllTools() =>
        Registry(Scanner, Reporter, Strict, Defaulted, Undocumented);
}
