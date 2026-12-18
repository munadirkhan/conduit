namespace Conduit.Server.Contracts;

/// <summary>
/// A workflow arranged into execution order. Steps sharing a stage have no dependency
/// between them and may run concurrently; stage N never starts before stage N-1 settles.
/// </summary>
/// <param name="Steps">Every step, in stage order.</param>
/// <param name="StageCount">Number of stages, zero for an empty workflow.</param>
/// <param name="CyclicStepIds">
/// Steps that form a cycle. Non-empty means no execution order exists and the rest of
/// the plan is incomplete.
/// </param>
public sealed record ExecutionPlanResponse(
    IReadOnlyList<PlannedStepResponse> Steps,
    int StageCount,
    IReadOnlyList<string> CyclicStepIds);

/// <summary>One step's position in the plan.</summary>
/// <param name="Id">The step id.</param>
/// <param name="Name">The step's display name.</param>
/// <param name="Stage">Zero-based execution stage.</param>
/// <param name="DependsOn">Ids of the steps with an edge arriving at this one.</param>
public sealed record PlannedStepResponse(
    string Id,
    string Name,
    int Stage,
    IReadOnlyList<string> DependsOn);
