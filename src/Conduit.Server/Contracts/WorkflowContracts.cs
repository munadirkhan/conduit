using Conduit.Core.Workflows;

namespace Conduit.Server.Contracts;

/// <summary>
/// One row of the workflow list. The full definition is deliberately omitted: a list
/// page shows dozens of workflows and none of them needs the graph.
/// </summary>
/// <param name="Id">Stable workflow identifier, used in every other workflow route.</param>
/// <param name="Name">Display name.</param>
/// <param name="Description">Free-text description, empty when none was supplied.</param>
/// <param name="StepCount">Number of steps in the stored definition.</param>
/// <param name="Revision">Incremented on every save, so a client can detect a change.</param>
/// <param name="UpdatedAt">When the definition was last written.</param>
public sealed record WorkflowSummaryResponse(
    string Id,
    string Name,
    string Description,
    int StepCount,
    int Revision,
    DateTimeOffset UpdatedAt);

/// <summary>
/// The body of a workflow create-or-replace request. The id comes from the route, not
/// from the body, so a definition cannot be written under an id other than the one it
/// was addressed to.
/// </summary>
public sealed record SaveWorkflowRequest
{
    /// <summary>Display name. Required and must not be blank.</summary>
    public string? Name { get; init; }

    /// <summary>Free-text description shown in the designer.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>The steps of the graph. A workflow with no steps is accepted but does nothing.</summary>
    public IReadOnlyList<WorkflowStepRequest> Steps { get; init; } = [];

    /// <summary>Dependencies between steps.</summary>
    public IReadOnlyList<WorkflowEdgeRequest> Edges { get; init; } = [];

    /// <summary>Values the operator must supply when starting a run.</summary>
    public IReadOnlyList<WorkflowInputRequest> Inputs { get; init; } = [];
}

/// <summary>A value the operator supplies when starting a run.</summary>
public sealed record WorkflowInputRequest
{
    /// <summary>Input name, referenced by <see cref="WorkflowInputBinding"/>. Required.</summary>
    public string? Name { get; init; }

    /// <summary>Help text shown next to the field when a run is started.</summary>
    public string Description { get; init; } = string.Empty;

    /// <summary>Value used when the operator supplies none.</summary>
    public string? Default { get; init; }

    /// <summary>When true the operator must supply a value that has no default.</summary>
    public bool Required { get; init; } = true;
}

/// <summary>One tool invocation in the graph.</summary>
public sealed record WorkflowStepRequest
{
    /// <summary>Step identifier, unique within the workflow. Required.</summary>
    public string? Id { get; init; }

    /// <summary>Display name shown on the canvas and in run details. Required.</summary>
    public string? Name { get; init; }

    /// <summary>Id of the registered tool this step drives. Required.</summary>
    public string? ToolId { get; init; }

    /// <summary>Parameter name to bound value. Keys must match the tool's parameters.</summary>
    public IReadOnlyDictionary<string, ArgumentBindingRequest> Arguments { get; init; } =
        new Dictionary<string, ArgumentBindingRequest>();

    /// <summary>Set to fan this step out over a collection output of an upstream step.</summary>
    public ForEachRequest? ForEach { get; init; }

    /// <summary>Retry behaviour. Omitted means a single attempt.</summary>
    public RetryPolicyRequest? Retry { get; init; }

    /// <summary>When true a failure marks the step failed but lets the run continue.</summary>
    public bool ContinueOnError { get; init; }

    /// <summary>Per-invocation timeout in seconds.</summary>
    public int TimeoutSeconds { get; init; } = 3600;

    /// <summary>Designer canvas position, carried so layout survives a round trip.</summary>
    public double CanvasX { get; init; }

    /// <inheritdoc cref="CanvasX"/>
    public double CanvasY { get; init; }
}

/// <summary>Fans a step out over a collection produced upstream.</summary>
public sealed record ForEachRequest
{
    /// <summary>Id of the step producing the collection. Required.</summary>
    public string? SourceStepId { get; init; }

    /// <summary>Name of that step's collection output. Required.</summary>
    public string? SourceOutputName { get; init; }

    /// <summary>Upper bound on simultaneous invocations. 1 keeps the fan-out sequential.</summary>
    public int MaxParallelism { get; init; } = 1;
}

/// <summary>How many times a failing step is retried, and how long between attempts.</summary>
public sealed record RetryPolicyRequest
{
    /// <summary>Total attempts including the first. 1 disables retrying.</summary>
    public int MaxAttempts { get; init; } = 1;

    /// <summary>Delay between attempts in seconds.</summary>
    public int DelaySeconds { get; init; } = 5;
}

/// <summary>A dependency from one step to another.</summary>
public sealed record WorkflowEdgeRequest
{
    /// <summary>Id of the upstream step. Required.</summary>
    public string? FromStepId { get; init; }

    /// <summary>Id of the downstream step. Required.</summary>
    public string? ToStepId { get; init; }

    /// <summary>When the downstream step is allowed to run, given how the source finished.</summary>
    public EdgeCondition Condition { get; init; } = EdgeCondition.OnSuccess;
}

/// <summary>
/// The value supplied to a tool parameter, as a tagged union. <see cref="Kind"/> selects
/// which of the remaining members is read; the others are ignored.
/// </summary>
public sealed record ArgumentBindingRequest
{
    /// <summary>
    /// One of <c>literal</c>, <c>stepOutput</c>, <c>loopItem</c> or <c>input</c>.
    /// Required.
    /// </summary>
    public string? Kind { get; init; }

    /// <summary>For <c>literal</c>: the constant written onto the command line.</summary>
    public string? Value { get; init; }

    /// <summary>For <c>stepOutput</c>: the id of the step producing the value.</summary>
    public string? StepId { get; init; }

    /// <summary>For <c>stepOutput</c>: the name of that step's output.</summary>
    public string? OutputName { get; init; }

    /// <summary>For <c>input</c>: the name of the workflow input to read.</summary>
    public string? InputName { get; init; }
}
