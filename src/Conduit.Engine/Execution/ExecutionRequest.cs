using Conduit.Core.Nodes;
using Conduit.Core.Workflows;

namespace Conduit.Engine.Execution;

/// <summary>Everything the executor needs to carry out one run.</summary>
public sealed record ExecutionRequest
{
    public required WorkflowDefinition Workflow { get; init; }

    /// <summary>
    /// Id to execute under. Supply it when the caller has already handed this id out,
    /// so that every event the observer sees carries the id the watcher is filtering on;
    /// left unset, the run gets a fresh one.
    /// </summary>
    public Guid? RunId { get; init; }

    /// <summary>Nodes available to schedule onto. A step runs on the first that has its tool.</summary>
    public required IReadOnlyList<ExecutionNode> Nodes { get; init; }

    /// <summary>Operator-supplied values for the workflow's declared inputs.</summary>
    public IReadOnlyDictionary<string, string> Inputs { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Generate and record every command without running any of them. Values that are
    /// only knowable at runtime are rendered as placeholders.
    /// </summary>
    public bool DryRun { get; init; }

    public string StartedBy { get; init; } = "system";

    /// <summary>Case this run is performed under, recorded for traceability.</summary>
    public string? CaseNumber { get; init; }
}
