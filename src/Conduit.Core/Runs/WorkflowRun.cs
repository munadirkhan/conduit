namespace Conduit.Core.Runs;

/// <summary>One execution of a workflow definition.</summary>
public sealed class WorkflowRun
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string WorkflowId { get; set; }
    public required string WorkflowName { get; set; }

    public ExecutionStatus Status { get; set; } = ExecutionStatus.Pending;
    public DateTimeOffset QueuedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    /// <summary>Operator-supplied values, keyed by workflow input name.</summary>
    public Dictionary<string, string> Inputs { get; set; } = [];

    /// <summary>True when the run only generated commands and did not execute them.</summary>
    public bool DryRun { get; set; }

    public List<StepExecution> Steps { get; set; } = [];

    public string? FailureReason { get; set; }

    public TimeSpan? Duration =>
        StartedAt is { } s && CompletedAt is { } c ? c - s : null;
}

/// <summary>
/// A single process invocation. A ForEach step produces one of these per item, each
/// carrying the same <see cref="StepId"/> and a distinct <see cref="LoopIndex"/>.
/// </summary>
public sealed class StepExecution
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid RunId { get; set; }

    public required string StepId { get; set; }
    public required string StepName { get; set; }
    public required string ToolId { get; set; }

    /// <summary>Null for an ordinary step; the zero-based item index for a ForEach expansion.</summary>
    public int? LoopIndex { get; set; }

    /// <summary>The item this invocation was expanded for, kept so the UI can label it.</summary>
    public string? LoopItem { get; set; }

    /// <summary>Execution order assigned by the planner. Equal values may run concurrently.</summary>
    public int Stage { get; set; }

    /// <summary>
    /// Node this invocation ran on, and the build of the tool that was installed there
    /// at the time. Recorded on every execution rather than derived later: an examiner
    /// asked months afterwards to validate a result needs to know which machine and
    /// which build produced it, and by then the node may have been upgraded.
    /// </summary>
    public string NodeName { get; set; } = string.Empty;

    /// <inheritdoc cref="NodeName"/>
    public string ApplicationVersion { get; set; } = "unknown";

    public string Executable { get; set; } = string.Empty;
    public List<string> Arguments { get; set; } = [];

    /// <summary>The generated command, exactly as shown to the operator before running.</summary>
    public string CommandLine { get; set; } = string.Empty;

    public ExecutionStatus Status { get; set; } = ExecutionStatus.Pending;
    public int Attempt { get; set; }
    public int? ExitCode { get; set; }
    public string Stdout { get; set; } = string.Empty;
    public string Stderr { get; set; } = string.Empty;
    public string? SkipReason { get; set; }

    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public TimeSpan? Duration =>
        StartedAt is { } s && CompletedAt is { } c ? c - s : null;

    /// <summary>Stable key used to address this invocation in the UI and in logs.</summary>
    public string Key => LoopIndex is { } i ? $"{StepId}#{i}" : StepId;
}
