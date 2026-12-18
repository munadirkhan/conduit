using Conduit.Triage.Cli;
using Conduit.Triage.Commands;

namespace Conduit.Triage;

/// <summary>
/// Process entry point for the <c>conduit-triage</c> CLI.
/// </summary>
public static class Program
{
    /// <summary>
    /// Parses the command line, dispatches to a command and maps every failure onto the documented
    /// exit codes.
    /// </summary>
    /// <param name="args">Raw process arguments.</param>
    /// <returns>One of the values of <see cref="ExitCode"/>.</returns>
    public static async Task<int> Main(string[] args)
    {
        using CancellationTokenSource cancellation = new();

        // Ctrl+C unwinds cooperatively rather than killing the process: a half-written manifest
        // that looks complete is worse than no manifest at all.
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cancellation.Cancel();
        };

        try
        {
            return (int)await DispatchAsync(args, cancellation.Token).ConfigureAwait(false);
        }
        catch (UsageException ex)
        {
            Console.Error.WriteLine($"conduit-triage: {ex.Message}");
            Console.Error.WriteLine("Run 'conduit-triage --help' for usage.");
            return (int)ExitCode.UsageError;
        }
        catch (OperationCanceledException)
        {
            Console.Error.WriteLine("conduit-triage: cancelled.");
            return (int)ExitCode.RuntimeError;
        }
        catch (Exception ex)
        {
            // Everything else is an I/O or runtime failure. The orchestrator branches on the exit
            // code, so an unhandled exception must still leave through the documented door rather
            // than as a .NET crash dump with exit code 134.
            Console.Error.WriteLine($"conduit-triage: {ex.GetType().Name}: {ex.Message}");
            return (int)ExitCode.RuntimeError;
        }
    }

    private static async Task<ExitCode> DispatchAsync(string[] args, CancellationToken cancellationToken)
    {
        if (args.Length == 0)
        {
            // No command is a usage error, but the help is what the operator needs to see.
            Console.Error.WriteLine(HelpText.Global);
            return ExitCode.UsageError;
        }

        string command = args[0];

        if (ArgParser.IsHelpFlag(command))
        {
            Console.WriteLine(HelpText.Global);
            return ExitCode.Success;
        }

        if (string.Equals(command, "--version", StringComparison.Ordinal))
        {
            Console.WriteLine($"{TriageVersion.ToolName} {TriageVersion.Value}");
            return ExitCode.Success;
        }

        if (command.StartsWith('-'))
        {
            throw new UsageException($"unknown option '{command}'. Expected a command: scan, identify, verify or report.");
        }

        string[] rest = args[1..];

        return command switch
        {
            "scan" => await ScanCommand.RunAsync(rest, cancellationToken).ConfigureAwait(false),
            "identify" => await IdentifyCommand.RunAsync(rest, cancellationToken).ConfigureAwait(false),
            "verify" => await VerifyCommand.RunAsync(rest, cancellationToken).ConfigureAwait(false),
            "report" => await ReportCommand.RunAsync(rest, cancellationToken).ConfigureAwait(false),
            _ => throw new UsageException(
                $"unknown command '{command}'. Expected one of: scan, identify, verify, report."),
        };
    }
}
