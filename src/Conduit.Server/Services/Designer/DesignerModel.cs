using Conduit.Core.Workflows;

namespace Conduit.Server.Services.Designer;

/// <summary>
/// The designer's working copy of a workflow.
/// </summary>
/// <remarks>
/// The domain model is immutable records, which is right for something that gets
/// validated, planned and executed, and wrong for something a person is dragging around
/// a canvas. Rather than rebuild a record graph on every pointer move, the designer
/// edits this mutable mirror and converts once, on save. The conversion in both
/// directions is total and lossless, which is what keeps the two from drifting.
/// </remarks>
public sealed class DesignerModel
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public List<DesignerInput> Inputs { get; set; } = [];
    public List<DesignerStep> Steps { get; set; } = [];
    public List<DesignerEdge> Edges { get; set; } = [];

    public DesignerStep? Find(string id) => Steps.FirstOrDefault(s => s.Id == id);

    public static DesignerModel FromDefinition(WorkflowDefinition d) => new()
    {
        Id = d.Id,
        Name = d.Name,
        Description = d.Description,
        Inputs = [.. d.Inputs.Select(i => new DesignerInput
        {
            Name = i.Name, Description = i.Description, Default = i.Default ?? "", Required = i.Required
        })],
        Steps = [.. d.Steps.Select(DesignerStep.From)],
        Edges = [.. d.Edges.Select(e => new DesignerEdge
        {
            FromStepId = e.FromStepId, ToStepId = e.ToStepId, Condition = e.Condition
        })]
    };

    public WorkflowDefinition ToDefinition() => new()
    {
        Id = Id,
        Name = Name,
        Description = Description,
        Inputs = [.. Inputs.Select(i => new WorkflowInput
        {
            Name = i.Name,
            Description = i.Description,
            Default = string.IsNullOrWhiteSpace(i.Default) ? null : i.Default,
            Required = i.Required
        })],
        Steps = [.. Steps.Select(s => s.ToStep())],
        Edges = [.. Edges.Select(e => new WorkflowEdge
        {
            FromStepId = e.FromStepId, ToStepId = e.ToStepId, Condition = e.Condition
        })]
    };

    /// <summary>
    /// Produces an id that is unique within this workflow, derived from the tool so it
    /// reads meaningfully in logs rather than being a GUID.
    /// </summary>
    public string NextStepId(string toolId)
    {
        var stem = toolId.Split('.').Last();
        if (Steps.All(s => s.Id != stem))
        {
            return stem;
        }

        for (var n = 2; ; n++)
        {
            var candidate = $"{stem}-{n}";
            if (Steps.All(s => s.Id != candidate))
            {
                return candidate;
            }
        }
    }
}

public sealed class DesignerInput
{
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Default { get; set; } = "";
    public bool Required { get; set; } = true;
}

public sealed class DesignerStep
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string ToolId { get; set; } = "";
    public double X { get; set; }
    public double Y { get; set; }

    public Dictionary<string, DesignerArgument> Arguments { get; set; } = [];

    public bool IteratesOverCollection { get; set; }
    public string ForEachStepId { get; set; } = "";
    public string ForEachOutput { get; set; } = "";
    public int MaxParallelism { get; set; } = 1;

    public int MaxAttempts { get; set; } = 1;
    public int RetryDelaySeconds { get; set; } = 5;
    public bool ContinueOnError { get; set; }
    public int TimeoutSeconds { get; set; } = 3600;

    public static DesignerStep From(WorkflowStep s) => new()
    {
        Id = s.Id,
        Name = s.Name,
        ToolId = s.ToolId,
        X = s.CanvasX,
        Y = s.CanvasY,
        Arguments = s.Arguments.ToDictionary(kv => kv.Key, kv => DesignerArgument.From(kv.Value)),
        IteratesOverCollection = s.ForEach is not null,
        ForEachStepId = s.ForEach?.SourceStepId ?? "",
        ForEachOutput = s.ForEach?.SourceOutputName ?? "",
        MaxParallelism = s.ForEach?.MaxParallelism ?? 1,
        MaxAttempts = s.Retry.MaxAttempts,
        RetryDelaySeconds = s.Retry.DelaySeconds,
        ContinueOnError = s.ContinueOnError,
        TimeoutSeconds = s.TimeoutSeconds
    };

    public WorkflowStep ToStep() => new()
    {
        Id = Id,
        Name = Name,
        ToolId = ToolId,
        CanvasX = X,
        CanvasY = Y,
        // An argument the operator left blank is omitted rather than bound to "", so the
        // tool's own default applies instead of an empty value being forced onto it.
        Arguments = Arguments
            .Where(kv => kv.Value.IsSet)
            .ToDictionary(kv => kv.Key, kv => kv.Value.ToBinding()),
        ForEach = IteratesOverCollection && !string.IsNullOrWhiteSpace(ForEachStepId)
            ? new ForEachSpec
            {
                SourceStepId = ForEachStepId,
                SourceOutputName = ForEachOutput,
                MaxParallelism = Math.Max(1, MaxParallelism)
            }
            : null,
        Retry = new RetryPolicy { MaxAttempts = Math.Max(1, MaxAttempts), DelaySeconds = RetryDelaySeconds },
        ContinueOnError = ContinueOnError,
        TimeoutSeconds = TimeoutSeconds
    };
}

public enum BindingKind
{
    Literal,
    StepOutput,
    LoopItem,
    WorkflowInput
}

public sealed class DesignerArgument
{
    public BindingKind Kind { get; set; } = BindingKind.Literal;
    public string Literal { get; set; } = "";
    public string SourceStepId { get; set; } = "";
    public string SourceOutput { get; set; } = "";
    public string InputName { get; set; } = "";

    public bool IsSet => Kind switch
    {
        BindingKind.Literal => !string.IsNullOrWhiteSpace(Literal),
        BindingKind.StepOutput => !string.IsNullOrWhiteSpace(SourceStepId) && !string.IsNullOrWhiteSpace(SourceOutput),
        BindingKind.WorkflowInput => !string.IsNullOrWhiteSpace(InputName),
        BindingKind.LoopItem => true,
        _ => false
    };

    public static DesignerArgument From(ArgumentBinding binding) => binding switch
    {
        LiteralBinding l => new DesignerArgument { Kind = BindingKind.Literal, Literal = l.Value },
        StepOutputBinding s => new DesignerArgument
        {
            Kind = BindingKind.StepOutput, SourceStepId = s.StepId, SourceOutput = s.OutputName
        },
        WorkflowInputBinding w => new DesignerArgument { Kind = BindingKind.WorkflowInput, InputName = w.InputName },
        LoopItemBinding => new DesignerArgument { Kind = BindingKind.LoopItem },
        _ => new DesignerArgument()
    };

    public ArgumentBinding ToBinding() => Kind switch
    {
        BindingKind.StepOutput => new StepOutputBinding(SourceStepId, SourceOutput),
        BindingKind.LoopItem => new LoopItemBinding(),
        BindingKind.WorkflowInput => new WorkflowInputBinding(InputName),
        _ => new LiteralBinding(Literal)
    };

    /// <summary>Short text shown on the canvas node so bindings are visible without opening the inspector.</summary>
    public string Summary() => Kind switch
    {
        BindingKind.StepOutput => $"← {SourceStepId}.{SourceOutput}",
        BindingKind.LoopItem => "← each item",
        BindingKind.WorkflowInput => $"← input:{InputName}",
        _ => Literal
    };
}

public sealed class DesignerEdge
{
    public string FromStepId { get; set; } = "";
    public string ToStepId { get; set; } = "";
    public EdgeCondition Condition { get; set; } = EdgeCondition.OnSuccess;
}
