using Conduit.Core.Workflows;

namespace Conduit.Engine.Tests.Fixtures;

/// <summary>
/// Assembles a <see cref="WorkflowDefinition"/> without repeating object initialisers in
/// every test. Steps default to the scanner tool, which declares nothing required, so a
/// graph-shape test does not have to care about arguments.
/// </summary>
internal sealed class WorkflowBuilder
{
    private readonly List<WorkflowStep> _steps = [];
    private readonly List<WorkflowEdge> _edges = [];
    private readonly List<WorkflowInput> _inputs = [];

    public static WorkflowBuilder New() => new();

    public static Dictionary<string, ArgumentBinding> Args(
        params (string Name, ArgumentBinding Binding)[] bindings) =>
        bindings.ToDictionary(b => b.Name, b => b.Binding, StringComparer.Ordinal);

    public WorkflowBuilder Step(
        string id,
        string toolId = TestTools.ScannerId,
        IReadOnlyDictionary<string, ArgumentBinding>? arguments = null,
        ForEachSpec? forEach = null)
    {
        _steps.Add(new WorkflowStep
        {
            Id = id,
            Name = id,
            ToolId = toolId,
            Arguments = arguments ?? new Dictionary<string, ArgumentBinding>(),
            ForEach = forEach
        });
        return this;
    }

    public WorkflowBuilder Steps(params string[] ids)
    {
        foreach (var id in ids)
        {
            Step(id);
        }
        return this;
    }

    public WorkflowBuilder Edge(string from, string to, EdgeCondition condition = EdgeCondition.OnSuccess)
    {
        _edges.Add(new WorkflowEdge { FromStepId = from, ToStepId = to, Condition = condition });
        return this;
    }

    /// <summary>Adds each id as a step and joins consecutive ids with an edge.</summary>
    public WorkflowBuilder Chain(params string[] ids)
    {
        Steps(ids);
        for (var i = 1; i < ids.Length; i++)
        {
            Edge(ids[i - 1], ids[i]);
        }
        return this;
    }

    public WorkflowBuilder Input(string name, bool required = true, string? defaultValue = null)
    {
        _inputs.Add(new WorkflowInput { Name = name, Required = required, Default = defaultValue });
        return this;
    }

    public WorkflowDefinition Build() => new()
    {
        Id = "wf",
        Name = "Test workflow",
        Steps = _steps,
        Edges = _edges,
        Inputs = _inputs
    };
}
