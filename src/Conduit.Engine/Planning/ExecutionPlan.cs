using Conduit.Core.Workflows;

namespace Conduit.Engine.Planning;

/// <summary>
/// A workflow arranged into execution order. Steps sharing a stage have no dependency
/// between them and may run concurrently; stage N never starts before stage N-1 settles.
/// </summary>
public sealed record ExecutionPlan
{
    public required IReadOnlyList<PlannedStep> Steps { get; init; }

    /// <summary>Step ids that form a cycle, when one was found. Empty for a valid plan.</summary>
    public IReadOnlyList<string> CyclicStepIds { get; init; } = [];

    public bool HasCycle => CyclicStepIds.Count > 0;

    public int StageCount => Steps.Count == 0 ? 0 : Steps.Max(s => s.Stage) + 1;

    public IEnumerable<IGrouping<int, PlannedStep>> Stages =>
        Steps.GroupBy(s => s.Stage).OrderBy(g => g.Key);
}

public sealed record PlannedStep
{
    public required WorkflowStep Step { get; init; }
    public required int Stage { get; init; }

    /// <summary>Edges arriving at this step, carrying the condition that gates it.</summary>
    public required IReadOnlyList<WorkflowEdge> Incoming { get; init; }

    /// <summary>Every step this one transitively depends on.</summary>
    public required IReadOnlySet<string> Ancestors { get; init; }
}
