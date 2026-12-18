namespace Conduit.Core.Workflows;

/// <summary>
/// A directed acyclic graph of tool invocations. The definition is inert data: it is
/// validated and planned without touching the filesystem, which is what makes a dry
/// run possible before any evidence is read.
/// </summary>
public sealed record WorkflowDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string Description { get; init; } = string.Empty;

    public IReadOnlyList<WorkflowStep> Steps { get; init; } = [];
    public IReadOnlyList<WorkflowEdge> Edges { get; init; } = [];

    /// <summary>Values the operator must supply when starting a run.</summary>
    public IReadOnlyList<WorkflowInput> Inputs { get; init; } = [];

    public WorkflowStep? FindStep(string id) =>
        Steps.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.Ordinal));
}

public sealed record WorkflowInput
{
    public required string Name { get; init; }
    public string Description { get; init; } = string.Empty;
    public string? Default { get; init; }
    public bool Required { get; init; } = true;
}

public sealed record WorkflowStep
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ToolId { get; init; }

    /// <summary>Parameter name to bound value. Keys must match the tool's parameters.</summary>
    public IReadOnlyDictionary<string, ArgumentBinding> Arguments { get; init; } =
        new Dictionary<string, ArgumentBinding>();

    /// <summary>
    /// When set, this step is expanded into one invocation per element of the referenced
    /// collection output. Bindings inside the step may then use <see cref="LoopItemBinding"/>.
    /// </summary>
    public ForEachSpec? ForEach { get; init; }

    public RetryPolicy Retry { get; init; } = RetryPolicy.None;

    /// <summary>
    /// When true a non-zero exit code marks the step failed but lets the run continue,
    /// so one unreadable exhibit does not abandon the whole batch.
    /// </summary>
    public bool ContinueOnError { get; init; }

    public int TimeoutSeconds { get; init; } = 3600;

    /// <summary>Designer canvas position. Carried with the definition so layout survives a round trip.</summary>
    public double CanvasX { get; init; }
    public double CanvasY { get; init; }
}

/// <summary>Fans a step out over a collection produced upstream.</summary>
public sealed record ForEachSpec
{
    public required string SourceStepId { get; init; }
    public required string SourceOutputName { get; init; }

    /// <summary>Upper bound on simultaneous invocations. 1 keeps the fan-out sequential.</summary>
    public int MaxParallelism { get; init; } = 1;
}

public sealed record RetryPolicy
{
    public static readonly RetryPolicy None = new() { MaxAttempts = 1 };

    public int MaxAttempts { get; init; } = 1;
    public int DelaySeconds { get; init; } = 5;
}

/// <summary>When the target step is allowed to run, given how the source finished.</summary>
public enum EdgeCondition
{
    OnSuccess,
    OnFailure,
    Always
}

public sealed record WorkflowEdge
{
    public required string FromStepId { get; init; }
    public required string ToStepId { get; init; }
    public EdgeCondition Condition { get; init; } = EdgeCondition.OnSuccess;
}
