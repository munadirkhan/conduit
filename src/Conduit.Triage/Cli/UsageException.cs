namespace Conduit.Triage.Cli;

/// <summary>
/// Signals a malformed command line. Thrown by the argument parser and by option validation, and
/// mapped to <see cref="ExitCode.UsageError"/> at the process boundary.
/// </summary>
public sealed class UsageException : Exception
{
    /// <summary>Creates a usage error with the given human-readable explanation.</summary>
    /// <param name="message">Explanation naming the offending flag or value.</param>
    public UsageException(string message)
        : base(message)
    {
    }
}
