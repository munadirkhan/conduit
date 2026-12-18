namespace Conduit.Triage.Cli;

/// <summary>
/// Process exit codes produced by <c>conduit-triage</c>.
/// </summary>
/// <remarks>
/// These values are part of the tool's contract with the workflow orchestrator that runs it as a
/// child process. The orchestrator branches on them, so the numeric values must never change.
/// </remarks>
public enum ExitCode
{
    /// <summary>The command completed and found nothing notable.</summary>
    Success = 0,

    /// <summary>
    /// The command completed, but produced findings: extension mismatches for <c>scan</c>, or hash
    /// differences, missing files or unverifiable files for <c>verify</c>.
    /// </summary>
    Findings = 1,

    /// <summary>The command line was malformed: an unknown flag, a missing value or a missing required option.</summary>
    UsageError = 2,

    /// <summary>The command could not run to completion because of an I/O or runtime failure.</summary>
    RuntimeError = 3,
}
