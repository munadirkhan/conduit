using System.Text.Json;
using Conduit.Triage.Cli;
using Conduit.Triage.Model;
using Conduit.Triage.Scanning;

namespace Conduit.Triage.Commands;

/// <summary>
/// The <c>identify</c> command: hash and identify a single file, printing one JSON entry.
/// </summary>
public static class IdentifyCommand
{
    private static readonly OptionSpec[] Options =
    [
        new OptionSpec("--file", TakesValue: true, Required: true, "<path>", "File to identify."),
    ];

    /// <summary>Runs the command.</summary>
    /// <param name="args">Arguments that followed the command name.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>
    /// <see cref="ExitCode.Findings"/> when the file's extension disagrees with its contents,
    /// <see cref="ExitCode.RuntimeError"/> when it could not be read, otherwise
    /// <see cref="ExitCode.Success"/>.
    /// </returns>
    public static async Task<ExitCode> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        if (ArgParser.WantsHelp(args))
        {
            Console.WriteLine(HelpText.Identify);
            return ExitCode.Success;
        }

        ParsedArguments parsed = ArgParser.Parse("identify", args, Options);
        string file = parsed.GetValue("--file");

        if (!File.Exists(file))
        {
            throw new UsageException($"option '--file' must name an existing file; '{file}' was not found.");
        }

        string fullPath = Path.GetFullPath(file);
        string root = Path.GetDirectoryName(fullPath) ?? string.Empty;

        FileEntry entry = await DirectoryScanner
            .InspectAsync(fullPath, root, maxHashBytes: null, cancellationToken)
            .ConfigureAwait(false);

        Console.WriteLine(JsonSerializer.Serialize(entry, TriageJsonContext.Default.FileEntry));

        if (entry.Error is not null)
        {
            return ExitCode.RuntimeError;
        }

        return entry.ExtensionMismatch ? ExitCode.Findings : ExitCode.Success;
    }
}
