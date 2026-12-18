using Conduit.Core.Tools;

namespace Conduit.Engine;

/// <summary>
/// The catalogue of tools Conduit knows how to drive.
/// </summary>
/// <remarks>
/// Every definition here was written from a published command-line reference, and each
/// one carries the URL it came from in <see cref="ToolDefinition.ReferenceUrl"/>. Where a
/// vendor does not publish a CLI reference, the tool is registered with
/// <see cref="ToolDefinition.ArgumentsUndocumented"/> set and no invented parameters: the
/// operator supplies the arguments and the UI marks the step as unverified. Guessing at
/// flag names would produce a workflow that looks right in the designer and fails on the
/// node, which is worse than admitting the gap.
/// </remarks>
public sealed class ToolRegistry
{
    private readonly Dictionary<string, ToolDefinition> _tools;

    public ToolRegistry(IEnumerable<ToolDefinition>? tools = null)
    {
        _tools = (tools ?? BuiltIn()).ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyDictionary<string, ToolDefinition> Tools => _tools;

    public ToolDefinition? Find(string id) =>
        _tools.TryGetValue(id, out var tool) ? tool : null;

    public void Register(ToolDefinition tool) => _tools[tool.Id] = tool;

    public static IEnumerable<ToolDefinition> BuiltIn() =>
    [
        TriageScan,
        TriageIdentify,
        TriageVerify,
        TriageReport,
        MagnetResponse,
        AxiomProcess
    ];

    // ---------------------------------------------------------------------
    // conduit-triage — the tool shipped alongside this orchestrator.
    // ---------------------------------------------------------------------

    public static ToolDefinition TriageScan { get; } = new()
    {
        Id = "triage.scan",
        Name = "Triage Scan",
        Vendor = "Conduit",
        Executable = "conduit-triage",
        Verb = "scan",
        ArgumentStyle = ArgumentStyle.GnuSpaceSeparated,
        // 1 means the scan completed and found extension mismatches, which is a result,
        // not a fault. Only 2 (usage) and 3 (I/O) are real failures.
        SuccessExitCodes = [0, 1],
        Description =
            "Hashes every file under a path, identifies its real type from magic bytes, and flags "
            + "files whose contents do not match their extension.",
        Parameters =
        [
            new ToolParameter
            {
                Name = "path", Flag = "--path", Required = true, Type = ParameterType.Path,
                Description = "Directory to scan."
            },
            new ToolParameter
            {
                Name = "recursive", Flag = "--recursive", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean, Default = "true",
                Description = "Descend into subdirectories."
            },
            new ToolParameter
            {
                Name = "maxSizeMb", Flag = "--max-size-mb", Type = ParameterType.Integer,
                Description = "Record but do not hash files larger than this."
            },
            new ToolParameter
            {
                Name = "out", Flag = "--out", Required = true, Type = ParameterType.Path,
                Description = "Path to write the JSON manifest to."
            }
        ],
        Outputs =
        [
            new ToolOutput
            {
                Name = "manifest", Source = OutputSource.ParameterEcho, Path = "out",
                Description = "Path of the manifest this scan produced."
            },
            new ToolOutput
            {
                Name = "scannedFiles", Source = OutputSource.JsonFile, FileParameter = "out",
                Type = OutputType.Collection, Path = "files.path",
                Description = "Every file recorded in the manifest. Iterate to fan a later step out over them."
            }
        ]
    };

    public static ToolDefinition TriageIdentify { get; } = new()
    {
        Id = "triage.identify",
        Name = "Triage Identify",
        Vendor = "Conduit",
        Executable = "conduit-triage",
        Verb = "identify",
        // As with scan, 1 reports a mismatch rather than a malfunction.
        SuccessExitCodes = [0, 1],
        Description = "Identifies a single file's real type from its magic bytes.",
        Parameters =
        [
            new ToolParameter
            {
                Name = "file", Flag = "--file", Required = true, Type = ParameterType.Path,
                Description = "File to identify."
            }
        ],
        Outputs =
        [
            new ToolOutput
            {
                Name = "detectedType", Source = OutputSource.StdoutJson, Path = "detectedType",
                Description = "Human-readable name of the detected format."
            },
            new ToolOutput
            {
                Name = "extensionMismatch", Source = OutputSource.StdoutJson, Path = "extensionMismatch",
                Description = "Whether the contents disagree with the file's extension."
            }
        ]
    };

    public static ToolDefinition TriageVerify { get; } = new()
    {
        Id = "triage.verify",
        Name = "Triage Verify",
        Vendor = "Conduit",
        Executable = "conduit-triage",
        Verb = "verify",
        Description =
            "Re-hashes every file in a manifest and compares against the recorded digest. "
            + "Exits non-zero if anything changed, which is the integrity gate after a transfer.",
        Parameters =
        [
            new ToolParameter
            {
                Name = "manifest", Flag = "--manifest", Required = true, Type = ParameterType.Path,
                Description = "Manifest produced by an earlier scan."
            },
            new ToolParameter
            {
                Name = "out", Flag = "--out", Type = ParameterType.Path,
                Description = "Optional path for the verification report."
            }
        ],
        Outputs =
        [
            new ToolOutput { Name = "report", Source = OutputSource.ParameterEcho, Path = "out" }
        ]
    };

    public static ToolDefinition TriageReport { get; } = new()
    {
        Id = "triage.report",
        Name = "Triage Report",
        Vendor = "Conduit",
        Executable = "conduit-triage",
        Verb = "report",
        Description = "Renders a manifest as Markdown or CSV for an examiner to read.",
        Parameters =
        [
            new ToolParameter
            {
                Name = "input", Flag = "--input", Required = true, Type = ParameterType.Path,
                Description = "Manifest to render."
            },
            new ToolParameter
            {
                Name = "format", Flag = "--format", Default = "md",
                Description = "md or csv."
            },
            new ToolParameter
            {
                Name = "out", Flag = "--out", Required = true, Type = ParameterType.Path,
                Description = "Path to write the report to."
            }
        ],
        Outputs =
        [
            new ToolOutput { Name = "report", Source = OutputSource.ParameterEcho, Path = "out" }
        ]
    };

    // ---------------------------------------------------------------------
    // Third-party tools.
    // ---------------------------------------------------------------------

    /// <summary>
    /// Magnet RESPONSE, a free volatile-data and triage collection tool.
    /// </summary>
    /// <remarks>
    /// Transcribed from the Magnet RESPONSE CLI Guide published in Magnet's own public
    /// GitHub repository. It is included because it is the one tool in this space whose
    /// complete command line is documented by the vendor, which makes it the honest proof
    /// that the generator handles a real third-party convention: RESPONSE uses Windows
    /// <c>/switch:value</c> form, not the GNU form the triage tool uses.
    /// </remarks>
    public static ToolDefinition MagnetResponse { get; } = new()
    {
        Id = "magnet.response",
        Name = "Magnet RESPONSE",
        Vendor = "Magnet Forensics",
        Executable = "MagnetRESPONSE.exe",
        ArgumentStyle = ArgumentStyle.WindowsColon,
        ReferenceUrl = "https://github.com/MagnetForensics/Magnet-RESPONSE-PowerShell",
        Description =
            "Collects volatile data, memory and targeted files from a live Windows endpoint. "
            + "If no capture switch is supplied the tool enables all of them.",
        Parameters =
        [
            new ToolParameter
            {
                Name = "accepteula", Flag = "/accepteula", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean, Default = "true",
                Description = "Accept the licence agreement instead of prompting. Required for unattended use."
            },
            new ToolParameter
            {
                Name = "unattended", Flag = "/unattended", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean, Default = "true",
                Description = "Suppress dialogs and exit automatically when collection finishes."
            },
            new ToolParameter
            {
                Name = "output", Flag = "/output", Required = true, Type = ParameterType.Path,
                Description = "Folder to write the collection to."
            },
            new ToolParameter
            {
                Name = "caseref", Flag = "/caseref", Required = true,
                Description = "Case reference recorded with the collection."
            },
            new ToolParameter
            {
                Name = "drive", Flag = "/drive",
                Description = "Drive letter to scan. Defaults to the system drive."
            },
            new ToolParameter
            {
                Name = "nodiagnosticdata", Flag = "/nodiagnosticdata", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean,
                Description = "Disable diagnostic logging, which is on unless this is supplied."
            },
            new ToolParameter
            {
                Name = "captureram", Flag = "/captureram", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean, Description = "Capture physical memory."
            },
            new ToolParameter
            {
                Name = "capturepagefile", Flag = "/capturepagefile", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean, Description = "Capture pagefile.sys."
            },
            new ToolParameter
            {
                Name = "capturevolatile", Flag = "/capturevolatile", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean, Description = "Capture volatile system state."
            },
            new ToolParameter
            {
                Name = "capturesystemfiles", Flag = "/capturesystemfiles", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean, Description = "Collect critical system files."
            },
            new ToolParameter
            {
                Name = "captureextendedprocessinfo", Flag = "/captureextendedprocessinfo",
                Kind = ParameterKind.Switch, Type = ParameterType.Boolean,
                Description = "Collect extended detail on running processes and loaded modules."
            },
            new ToolParameter
            {
                Name = "saveprocfiles", Flag = "/saveprocfiles", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean,
                Description = "Save copies of running process images. Requires captureextendedprocessinfo."
            },
            new ToolParameter
            {
                Name = "capturefiles", Flag = "/capturefiles",
                Description = "Comma-separated keywords matched against file names."
            },
            new ToolParameter
            {
                Name = "skipsystemfolders", Flag = "/skipsystemfolders", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean,
                Description = "Exclude Windows and Program Files from the keyword search. Requires capturefiles."
            },
            new ToolParameter
            {
                Name = "maxsize", Flag = "/maxsize", Type = ParameterType.Integer,
                Description = "Largest file in KB to collect from keyword matches."
            },
            new ToolParameter
            {
                Name = "captureransomnotes", Flag = "/captureransomnotes", Kind = ParameterKind.Switch,
                Type = ParameterType.Boolean, Description = "Collect suspected ransomware notes."
            }
        ],
        Outputs =
        [
            new ToolOutput
            {
                Name = "collectionPath", Source = OutputSource.ParameterEcho, Path = "output",
                Description = "Folder the collection was written to."
            }
        ]
    };

    /// <summary>
    /// Magnet AXIOM Process, registered as a pass-through.
    /// </summary>
    /// <remarks>
    /// AXIOM Process has a command-line interface and Magnet's own documentation refers to
    /// driving it with command-line arguments, but the vendor does not publish the flag
    /// names. Rather than invent them, this definition declares no parameters and accepts
    /// only raw operator-supplied arguments. The designer surfaces that as a warning so
    /// nobody mistakes an unverified step for a validated one.
    /// </remarks>
    public static ToolDefinition AxiomProcess { get; } = new()
    {
        Id = "magnet.axiom.process",
        Name = "Magnet AXIOM Process",
        Vendor = "Magnet Forensics",
        Executable = "AXIOMProcess.exe",
        ArgumentsUndocumented = true,
        Description =
            "Processes an evidence source into an AXIOM case. Magnet does not publish this tool's "
            + "command-line reference, so Conduit passes operator-supplied arguments through unchanged "
            + "and cannot validate them before the run.",
        Parameters = [],
        Outputs = []
    };
}
