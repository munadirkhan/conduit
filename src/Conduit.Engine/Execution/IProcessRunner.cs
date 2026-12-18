using Conduit.Core.Runs;

namespace Conduit.Engine.Execution;

/// <summary>
/// Launches a generated command. Abstracted so the executor can be tested without
/// spawning real processes, and so a remote agent implementation can be dropped in
/// later without the executor changing.
/// </summary>
public interface IProcessRunner
{
    Task<ProcessResult> RunAsync(
        CommandLine command,
        string workingDirectory,
        TimeSpan timeout,
        IProgress<ProcessOutputLine>? output,
        CancellationToken cancellationToken);
}

public sealed record ProcessResult
{
    public required int ExitCode { get; init; }
    public required string Stdout { get; init; }
    public required string Stderr { get; init; }

    /// <summary>True when the process was killed because it exceeded its timeout.</summary>
    public bool TimedOut { get; init; }

    /// <summary>Set when the process could not be started at all, e.g. the binary is missing.</summary>
    public string? StartupError { get; init; }

    public bool Succeeded => ExitCode == 0 && !TimedOut && StartupError is null;
}

public sealed record ProcessOutputLine(string Text, bool IsError);
