using Conduit.Core.Nodes;
using Conduit.Core.Workflows;
using Conduit.Data;
using Conduit.Engine;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Server.Services;

/// <summary>
/// Puts enough into an empty database that the application is usable on first launch:
/// this machine registered as a node, and a few workflows that actually run.
/// </summary>
public static class SeedData
{
    public const string LocalNodeName = "LOCAL-01";

    public static async Task EnsureSeededAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ConduitDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<WorkflowStore>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(SeedData));

        await db.Database.MigrateAsync(ct);

        await EnsureLocalNodeAsync(db, logger, ct);

        foreach (var workflow in SampleWorkflows())
        {
            if (await store.GetStoredAsync(workflow.Id, ct) is null)
            {
                await store.SaveAsync(workflow, ct);
                logger.LogInformation("Seeded sample workflow '{Name}'", workflow.Name);
            }
        }
    }

    private static async Task EnsureLocalNodeAsync(ConduitDbContext db, ILogger logger, CancellationToken ct)
    {
        var node = await db.Nodes.Include(n => n.Applications)
            .FirstOrDefaultAsync(n => n.Name == LocalNodeName, ct);

        var triagePath = ResolveTriageExecutable();
        var workDir = Path.Combine(Path.GetTempPath(), "conduit");
        Directory.CreateDirectory(workDir);

        if (node is null)
        {
            node = new ExecutionNode
            {
                Name = LocalNodeName,
                Address = "localhost",
                WorkingDirectory = workDir,
                Status = NodeStatus.Idle,
                LastSeenAt = DateTimeOffset.UtcNow,
                MaxConcurrency = Environment.ProcessorCount
            };
            db.Nodes.Add(node);
            logger.LogInformation("Registered local node at {Path}", triagePath);
        }
        else
        {
            node.Status = NodeStatus.Idle;
            node.LastSeenAt = DateTimeOffset.UtcNow;
            node.WorkingDirectory = workDir;
        }

        // Re-point the triage tools on every start: in development the executable moves
        // when the configuration changes, and a stale path is a confusing failure.
        foreach (var toolId in (string[])["triage.scan", "triage.identify", "triage.verify", "triage.report"])
        {
            var existing = node.Applications.FirstOrDefault(a => a.ToolId == toolId);
            if (existing is null)
            {
                node.Applications.Add(new RegisteredApplication
                {
                    NodeId = node.Id,
                    ToolId = toolId,
                    ExecutablePath = triagePath,
                    Version = ReadTriageVersion(triagePath)
                });
            }
            else
            {
                existing.ExecutablePath = triagePath;
                existing.Version = ReadTriageVersion(triagePath);
            }
        }

        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Locates the triage executable built alongside the server. Walks up from the
    /// server's output directory looking for the sibling project's build output, then
    /// falls back to the bare command so a copy installed on PATH still works.
    /// </summary>
    private static string ResolveTriageExecutable()
    {
        var exeName = OperatingSystem.IsWindows() ? "conduit-triage.exe" : "conduit-triage";
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            foreach (var configuration in (string[])["Debug", "Release"])
            {
                var candidate = Path.Combine(
                    directory.FullName, "src", "Conduit.Triage", "bin", configuration, "net10.0", exeName);

                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            directory = directory.Parent;
        }

        return exeName;
    }

    private static string ReadTriageVersion(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return "not installed";
            }

            var info = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
            return info.ProductVersion ?? info.FileVersion ?? "unknown";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "unknown";
        }
    }

    public static IEnumerable<WorkflowDefinition> SampleWorkflows() =>
    [
        ExhibitIntakeTriage(),
        IntakeWithFailureBranch(),
        PerFileIdentification()
    ];

    /// <summary>The straight-line case: scan an exhibit, prove it was not altered, report.</summary>
    private static WorkflowDefinition ExhibitIntakeTriage() => new()
    {
        Id = "sample.exhibit-intake",
        Name = "Exhibit intake triage",
        Description =
            "Hashes and type-identifies everything in an exhibit folder, re-verifies the hashes to prove "
            + "nothing changed during processing, then writes an examiner-readable report.",
        Inputs =
        [
            new WorkflowInput
            {
                Name = "evidencePath", Required = true,
                Description = "Folder holding the exhibit's files."
            },
            new WorkflowInput
            {
                Name = "outputDir", Required = true, Default = @"C:\conduit-output",
                Description = "Where manifests and reports are written."
            }
        ],
        Steps =
        [
            new WorkflowStep
            {
                Id = "scan", Name = "Scan exhibit", ToolId = "triage.scan",
                CanvasX = 80, CanvasY = 120,
                Arguments = new Dictionary<string, ArgumentBinding>
                {
                    ["path"] = new WorkflowInputBinding("evidencePath"),
                    ["recursive"] = new LiteralBinding("true"),
                    ["out"] = new LiteralBinding(@"{{input:outputDir}}\manifest-{{timestamp}}.json")
                }
            },
            new WorkflowStep
            {
                Id = "verify", Name = "Verify integrity", ToolId = "triage.verify",
                CanvasX = 380, CanvasY = 120,
                Arguments = new Dictionary<string, ArgumentBinding>
                {
                    ["manifest"] = new StepOutputBinding("scan", "manifest")
                }
            },
            new WorkflowStep
            {
                Id = "report", Name = "Write report", ToolId = "triage.report",
                CanvasX = 680, CanvasY = 120,
                Arguments = new Dictionary<string, ArgumentBinding>
                {
                    ["input"] = new StepOutputBinding("scan", "manifest"),
                    ["format"] = new LiteralBinding("md"),
                    ["out"] = new LiteralBinding(@"{{input:outputDir}}\triage-report-{{timestamp}}.md")
                }
            }
        ],
        Edges =
        [
            new WorkflowEdge { FromStepId = "scan", ToStepId = "verify" },
            new WorkflowEdge { FromStepId = "verify", ToStepId = "report" }
        ]
    };

    /// <summary>Shows conditional routing: a different report is produced when verification fails.</summary>
    private static WorkflowDefinition IntakeWithFailureBranch() => new()
    {
        Id = "sample.intake-with-branch",
        Name = "Intake with integrity branch",
        Description =
            "As the intake workflow, but routes to a separate report when hash verification fails, so a "
            + "tampered or truncated exhibit still produces a document rather than silence.",
        Inputs =
        [
            new WorkflowInput { Name = "evidencePath", Required = true },
            new WorkflowInput { Name = "outputDir", Required = true, Default = @"C:\conduit-output" }
        ],
        Steps =
        [
            new WorkflowStep
            {
                Id = "scan", Name = "Scan exhibit", ToolId = "triage.scan",
                CanvasX = 80, CanvasY = 180,
                Arguments = new Dictionary<string, ArgumentBinding>
                {
                    ["path"] = new WorkflowInputBinding("evidencePath"),
                    ["recursive"] = new LiteralBinding("true"),
                    ["out"] = new LiteralBinding(@"{{input:outputDir}}\manifest.json")
                }
            },
            new WorkflowStep
            {
                Id = "verify", Name = "Verify integrity", ToolId = "triage.verify",
                CanvasX = 380, CanvasY = 180,
                ContinueOnError = true,
                Arguments = new Dictionary<string, ArgumentBinding>
                {
                    ["manifest"] = new StepOutputBinding("scan", "manifest")
                }
            },
            new WorkflowStep
            {
                Id = "clean-report", Name = "Clean report", ToolId = "triage.report",
                CanvasX = 680, CanvasY = 80,
                Arguments = new Dictionary<string, ArgumentBinding>
                {
                    ["input"] = new StepOutputBinding("scan", "manifest"),
                    ["format"] = new LiteralBinding("md"),
                    ["out"] = new LiteralBinding(@"{{input:outputDir}}\report-verified.md")
                }
            },
            new WorkflowStep
            {
                Id = "exception-report", Name = "Integrity exception report", ToolId = "triage.report",
                CanvasX = 680, CanvasY = 300,
                Arguments = new Dictionary<string, ArgumentBinding>
                {
                    ["input"] = new StepOutputBinding("scan", "manifest"),
                    ["format"] = new LiteralBinding("csv"),
                    ["out"] = new LiteralBinding(@"{{input:outputDir}}\report-integrity-exception.csv")
                }
            }
        ],
        Edges =
        [
            new WorkflowEdge { FromStepId = "scan", ToStepId = "verify" },
            new WorkflowEdge { FromStepId = "verify", ToStepId = "clean-report", Condition = EdgeCondition.OnSuccess },
            new WorkflowEdge { FromStepId = "verify", ToStepId = "exception-report", Condition = EdgeCondition.OnFailure }
        ]
    };

    /// <summary>Shows fan-out: one invocation per file found by the scan, four at a time.</summary>
    private static WorkflowDefinition PerFileIdentification() => new()
    {
        Id = "sample.per-file-identify",
        Name = "Per-file identification sweep",
        Description =
            "Scans a folder, then runs a separate identification against every file it found. Demonstrates "
            + "fan-out: one process per item, bounded so a large exhibit does not saturate the node.",
        Inputs =
        [
            new WorkflowInput { Name = "evidencePath", Required = true },
            new WorkflowInput { Name = "outputDir", Required = true, Default = @"C:\conduit-output" }
        ],
        Steps =
        [
            new WorkflowStep
            {
                Id = "scan", Name = "Scan exhibit", ToolId = "triage.scan",
                CanvasX = 120, CanvasY = 160,
                Arguments = new Dictionary<string, ArgumentBinding>
                {
                    ["path"] = new WorkflowInputBinding("evidencePath"),
                    ["recursive"] = new LiteralBinding("true"),
                    ["out"] = new LiteralBinding(@"{{input:outputDir}}\sweep-manifest.json")
                }
            },
            new WorkflowStep
            {
                Id = "identify", Name = "Identify each file", ToolId = "triage.identify",
                CanvasX = 460, CanvasY = 160,
                ContinueOnError = true,
                ForEach = new ForEachSpec
                {
                    SourceStepId = "scan",
                    SourceOutputName = "scannedFiles",
                    MaxParallelism = 4
                },
                Arguments = new Dictionary<string, ArgumentBinding>
                {
                    ["file"] = new LoopItemBinding()
                }
            }
        ],
        Edges =
        [
            new WorkflowEdge { FromStepId = "scan", ToStepId = "identify" }
        ]
    };
}
