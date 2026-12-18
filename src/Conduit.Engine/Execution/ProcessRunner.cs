using System.Diagnostics;
using System.Text;
using Conduit.Core.Runs;

namespace Conduit.Engine.Execution;

/// <summary>
/// Runs a command as a child process on the local machine.
/// </summary>
public sealed class ProcessRunner : IProcessRunner
{
    /// <summary>
    /// Cap on retained output per stream. A tool that logs every file it touches can emit
    /// hundreds of megabytes; keeping it all would put the run database and the browser
    /// under memory pressure for no investigative benefit.
    /// </summary>
    private const int MaxCapturedChars = 256 * 1024;

    public async Task<ProcessResult> RunAsync(
        CommandLine command,
        string workingDirectory,
        TimeSpan timeout,
        IProgress<ProcessOutputLine>? output,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        var startInfo = new ProcessStartInfo
        {
            FileName = command.Executable,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory)
                ? Environment.CurrentDirectory
                : workingDirectory
        };

        // ArgumentList, not a joined string: the runtime performs the escaping, so a path
        // containing a space or a quote cannot be split into two arguments on the way in.
        foreach (var arg in command.Arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };

        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        // Reading both streams asynchronously is not optional. A process that fills the
        // stderr pipe while the parent is blocked reading stdout deadlocks, and it only
        // shows up on the one tool that happens to be chatty.
        process.OutputDataReceived += (_, e) => Capture(e.Data, stdout, output, isError: false);
        process.ErrorDataReceived += (_, e) => Capture(e.Data, stderr, output, isError: true);

        try
        {
            process.Start();
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return new ProcessResult
            {
                ExitCode = -1,
                Stdout = string.Empty,
                Stderr = string.Empty,
                StartupError = $"Could not start '{command.Executable}': {ex.Message}"
            };
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        using var timeoutSource = new CancellationTokenSource(timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

        var timedOut = false;
        try
        {
            await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);

            // Overload with no token flushes the redirected streams, so output produced
            // immediately before exit is not lost.
            process.WaitForExit();
        }
        catch (OperationCanceledException)
        {
            timedOut = timeoutSource.IsCancellationRequested;
            TryKill(process);

            if (!timedOut)
            {
                // Cancellation came from the caller, not the clock: surface it.
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        return new ProcessResult
        {
            ExitCode = timedOut ? -1 : SafeExitCode(process),
            Stdout = stdout.ToString(),
            Stderr = stderr.ToString(),
            TimedOut = timedOut
        };
    }

    private static void Capture(
        string? line,
        StringBuilder sink,
        IProgress<ProcessOutputLine>? output,
        bool isError)
    {
        if (line is null)
        {
            return;
        }

        lock (sink)
        {
            if (sink.Length < MaxCapturedChars)
            {
                sink.AppendLine(line);
            }
            else if (!sink.ToString(sink.Length - 1, 1).Equals("…", StringComparison.Ordinal))
            {
                sink.AppendLine("… output truncated …");
            }
        }

        output?.Report(new ProcessOutputLine(line, isError));
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                // Kill the whole tree: forensic tools routinely spawn helpers, and an
                // orphaned child keeps a lock on the evidence long after the run ended.
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException
                                      or System.ComponentModel.Win32Exception)
        {
            // The process exited between the check and the kill, or the OS refused.
            // Either way there is nothing useful left to do.
        }
    }

    private static int SafeExitCode(Process process)
    {
        try
        {
            return process.ExitCode;
        }
        catch (InvalidOperationException)
        {
            return -1;
        }
    }
}
