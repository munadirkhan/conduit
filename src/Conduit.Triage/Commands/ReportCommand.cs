using System.Text;
using Conduit.Triage.Cli;
using Conduit.Triage.Model;
using Conduit.Triage.Reporting;

namespace Conduit.Triage.Commands;

/// <summary>
/// The <c>report</c> command: render a manifest as Markdown or CSV.
/// </summary>
public static class ReportCommand
{
    private static readonly OptionSpec[] Options =
    [
        new OptionSpec("--input", TakesValue: true, Required: true, "<file.json>", "Manifest to render."),
        new OptionSpec("--out", TakesValue: true, Required: true, "<file>", "Document to write."),
        new OptionSpec("--format", TakesValue: true, Required: false, "md|csv", "Output format. Default: md."),
    ];

    /// <summary>Runs the command.</summary>
    /// <param name="args">Arguments that followed the command name.</param>
    /// <param name="cancellationToken">Cancels the read and write.</param>
    /// <returns><see cref="ExitCode.Success"/>; rendering surfaces findings but does not judge them.</returns>
    public static async Task<ExitCode> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        if (ArgParser.WantsHelp(args))
        {
            Console.WriteLine(HelpText.Report);
            return ExitCode.Success;
        }

        ParsedArguments parsed = ArgParser.Parse("report", args, Options);

        string input = parsed.GetValue("--input");
        string outPath = OutputFile.Prepare(parsed.GetValue("--out"));
        string format = parsed.GetValueOrDefault("--format", "md").ToLowerInvariant();

        if (format is not ("md" or "csv"))
        {
            throw new UsageException($"option '--format' expects 'md' or 'csv', but got '{format}'.");
        }

        ScanManifest manifest = await ManifestReader.ReadAsync(input, cancellationToken).ConfigureAwait(false);

        string document = format == "csv"
            ? ManifestRenderer.ToCsv(manifest)
            : ManifestRenderer.ToMarkdown(manifest);

        // No BOM: the manifest and its reports are routinely piped into other tools.
        await File.WriteAllTextAsync(outPath, document, new UTF8Encoding(false), cancellationToken)
            .ConfigureAwait(false);

        Console.WriteLine("conduit-triage report");
        Console.WriteLine($"  input           : {Path.GetFullPath(input)}");
        Console.WriteLine($"  format          : {format}");
        Console.WriteLine($"  files           : {manifest.FileCount}");
        Console.WriteLine($"  ext mismatches  : {manifest.MismatchCount}");
        Console.WriteLine($"  report          : {Path.GetFullPath(outPath)}");

        return ExitCode.Success;
    }
}
