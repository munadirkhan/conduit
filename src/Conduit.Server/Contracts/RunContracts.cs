using Conduit.Core.Runs;

namespace Conduit.Server.Contracts;

/// <summary>A request to execute a stored workflow.</summary>
public sealed record StartRunRequest
{
    /// <summary>Id of the workflow to run. Required.</summary>
    public string? WorkflowId { get; init; }

    /// <summary>
    /// Operator-supplied values keyed by workflow input name. Inputs that declare a
    /// default may be omitted.
    /// </summary>
    public IReadOnlyDictionary<string, string> Inputs { get; init; } =
        new Dictionary<string, string>();

    /// <summary>
    /// When true the run generates and records every command without executing any of
    /// them, which is how a workflow is proved before it touches evidence.
    /// </summary>
    public bool DryRun { get; init; }

    /// <summary>Case this run is performed under. Optional.</summary>
    public string? CaseNumber { get; init; }
}

/// <summary>Identifies a run that has been queued.</summary>
/// <param name="RunId">Id to poll for progress.</param>
/// <param name="WorkflowId">Workflow the run was started from.</param>
/// <param name="WorkflowName">That workflow's name at the time the run was queued.</param>
/// <param name="DryRun">Whether commands will be generated only.</param>
public sealed record StartRunResponse(
    Guid RunId,
    string WorkflowId,
    string WorkflowName,
    bool DryRun);

/// <summary>
/// One row of the run history. Step detail, including captured stdout and stderr, is
/// omitted here and served from the single-run route instead.
/// </summary>
/// <param name="Id">Run id.</param>
/// <param name="WorkflowId">Workflow the run was started from.</param>
/// <param name="WorkflowName">That workflow's name when the run was queued.</param>
/// <param name="Status">Current status.</param>
/// <param name="DryRun">Whether commands were generated only.</param>
/// <param name="QueuedAt">When the run was submitted.</param>
/// <param name="StartedAt">When the worker picked it up, null while queued.</param>
/// <param name="CompletedAt">When it settled, null while in flight.</param>
/// <param name="StepCount">Number of recorded invocations.</param>
/// <param name="FailureReason">Why the run failed, null otherwise.</param>
public sealed record RunSummaryResponse(
    Guid Id,
    string WorkflowId,
    string WorkflowName,
    ExecutionStatus Status,
    bool DryRun,
    DateTimeOffset QueuedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    int StepCount,
    string? FailureReason)
{
    /// <summary>Projects a run onto its summary.</summary>
    /// <param name="run">The run to summarise.</param>
    /// <returns>The summary row.</returns>
    public static RunSummaryResponse From(WorkflowRun run)
    {
        ArgumentNullException.ThrowIfNull(run);

        return new RunSummaryResponse(
            run.Id,
            run.WorkflowId,
            run.WorkflowName,
            run.Status,
            run.DryRun,
            run.QueuedAt,
            run.StartedAt,
            run.CompletedAt,
            run.Steps.Count,
            run.FailureReason);
    }
}
