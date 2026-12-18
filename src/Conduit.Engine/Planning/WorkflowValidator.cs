using Conduit.Core.Tools;
using Conduit.Core.Validation;
using Conduit.Core.Workflows;

namespace Conduit.Engine.Planning;

/// <summary>
/// Checks a workflow before anything is executed.
/// </summary>
/// <remarks>
/// Validation is the difference between a workflow that fails at 3am on stage nine and
/// one that is rejected in the designer. Every check here is one that would otherwise
/// surface as a confusing runtime error, so each returns a stable code the UI can pin to
/// the offending step.
/// </remarks>
public sealed class WorkflowValidator
{
    private readonly ExecutionPlanner _planner = new();

    public ValidationResult Validate(WorkflowDefinition workflow, IReadOnlyDictionary<string, ToolDefinition> tools)
    {
        ArgumentNullException.ThrowIfNull(workflow);
        ArgumentNullException.ThrowIfNull(tools);

        var issues = new List<ValidationIssue>();
        var stepsById = new Dictionary<string, WorkflowStep>(StringComparer.Ordinal);

        foreach (var step in workflow.Steps)
        {
            if (!stepsById.TryAdd(step.Id, step))
            {
                issues.Add(new ValidationIssue
                {
                    Code = "CND001",
                    StepId = step.Id,
                    Message = $"Duplicate step id '{step.Id}'. Step ids must be unique within a workflow."
                });
            }
        }

        foreach (var edge in workflow.Edges)
        {
            if (!stepsById.ContainsKey(edge.FromStepId))
            {
                issues.Add(new ValidationIssue
                {
                    Code = "CND002",
                    Message = $"Edge starts at '{edge.FromStepId}', which is not a step in this workflow."
                });
            }

            if (!stepsById.ContainsKey(edge.ToStepId))
            {
                issues.Add(new ValidationIssue
                {
                    Code = "CND002",
                    Message = $"Edge ends at '{edge.ToStepId}', which is not a step in this workflow."
                });
            }

            if (edge.FromStepId == edge.ToStepId)
            {
                issues.Add(new ValidationIssue
                {
                    Code = "CND003",
                    StepId = edge.FromStepId,
                    Message = $"Step '{edge.FromStepId}' is connected to itself."
                });
            }
        }

        var plan = _planner.Plan(workflow);
        if (plan.HasCycle)
        {
            issues.Add(new ValidationIssue
            {
                Code = "CND004",
                Message =
                    "The workflow contains a cycle, so no execution order exists. Steps involved: " +
                    string.Join(", ", plan.CyclicStepIds.Order(StringComparer.Ordinal)) + "."
            });
        }

        var ancestorsByStep = plan.Steps.ToDictionary(p => p.Step.Id, p => p.Ancestors, StringComparer.Ordinal);
        var declaredInputs = workflow.Inputs.Select(i => i.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var step in workflow.Steps)
        {
            if (!tools.TryGetValue(step.ToolId, out var tool))
            {
                issues.Add(new ValidationIssue
                {
                    Code = "CND005",
                    StepId = step.Id,
                    Message = $"Step '{step.Name}' uses tool '{step.ToolId}', which is not registered."
                });
                continue;
            }

            ValidateArguments(step, tool, workflow, stepsById, ancestorsByStep, declaredInputs, tools, issues);
            ValidateForEach(step, stepsById, ancestorsByStep, tools, issues);

            if (workflow.Steps.Count > 1
                && !workflow.Edges.Any(e => e.FromStepId == step.Id || e.ToStepId == step.Id))
            {
                issues.Add(new ValidationIssue
                {
                    Code = "CND012",
                    StepId = step.Id,
                    Severity = ValidationSeverity.Warning,
                    Message = $"Step '{step.Name}' is not connected to anything and will run on its own at stage 0."
                });
            }

            if (tool.ArgumentsUndocumented)
            {
                issues.Add(new ValidationIssue
                {
                    Code = "CND013",
                    StepId = step.Id,
                    Severity = ValidationSeverity.Warning,
                    Message =
                        $"'{tool.Name}' has no published command-line reference. Its arguments are passed " +
                        "through as supplied and cannot be checked before the run."
                });
            }
        }

        return ValidationResult.FromIssues(issues);
    }

    private static void ValidateArguments(
        WorkflowStep step,
        ToolDefinition tool,
        WorkflowDefinition workflow,
        IReadOnlyDictionary<string, WorkflowStep> stepsById,
        IReadOnlyDictionary<string, IReadOnlySet<string>> ancestorsByStep,
        IReadOnlySet<string> declaredInputs,
        IReadOnlyDictionary<string, ToolDefinition> tools,
        List<ValidationIssue> issues)
    {
        foreach (var (parameterName, binding) in step.Arguments)
        {
            if (!string.Equals(parameterName, CommandGenerator.PassThroughParameter, StringComparison.Ordinal)
                && tool.FindParameter(parameterName) is null)
            {
                issues.Add(new ValidationIssue
                {
                    Code = "CND006",
                    StepId = step.Id,
                    Message = $"'{tool.Name}' has no parameter named '{parameterName}'."
                });
            }

            switch (binding)
            {
                case StepOutputBinding sob:
                    ValidateStepOutputBinding(step, parameterName, sob, stepsById, ancestorsByStep, tools, issues);
                    break;

                case LoopItemBinding when step.ForEach is null:
                    issues.Add(new ValidationIssue
                    {
                        Code = "CND010",
                        StepId = step.Id,
                        Message =
                            $"Parameter '{parameterName}' binds to the loop item, but step '{step.Name}' " +
                            "does not iterate over anything."
                    });
                    break;

                case WorkflowInputBinding wib when !declaredInputs.Contains(wib.InputName):
                    issues.Add(new ValidationIssue
                    {
                        Code = "CND011",
                        StepId = step.Id,
                        Message =
                            $"Parameter '{parameterName}' binds to workflow input '{wib.InputName}', " +
                            "which this workflow does not declare."
                    });
                    break;
            }
        }

        foreach (var required in tool.Parameters.Where(p => p.Required))
        {
            var bound = step.Arguments.Keys.Any(k => string.Equals(k, required.Name, StringComparison.OrdinalIgnoreCase));
            if (!bound && string.IsNullOrEmpty(required.Default))
            {
                issues.Add(new ValidationIssue
                {
                    Code = "CND007",
                    StepId = step.Id,
                    Message = $"'{tool.Name}' requires '{required.Name}', which step '{step.Name}' does not supply."
                });
            }
        }
    }

    private static void ValidateStepOutputBinding(
        WorkflowStep step,
        string parameterName,
        StepOutputBinding binding,
        IReadOnlyDictionary<string, WorkflowStep> stepsById,
        IReadOnlyDictionary<string, IReadOnlySet<string>> ancestorsByStep,
        IReadOnlyDictionary<string, ToolDefinition> tools,
        List<ValidationIssue> issues)
    {
        if (!stepsById.TryGetValue(binding.StepId, out var source))
        {
            issues.Add(new ValidationIssue
            {
                Code = "CND008",
                StepId = step.Id,
                Message = $"Parameter '{parameterName}' reads from step '{binding.StepId}', which does not exist."
            });
            return;
        }

        if (tools.TryGetValue(source.ToolId, out var sourceTool)
            && sourceTool.FindOutput(binding.OutputName) is null)
        {
            issues.Add(new ValidationIssue
            {
                Code = "CND008",
                StepId = step.Id,
                Message =
                    $"Parameter '{parameterName}' reads output '{binding.OutputName}' from step " +
                    $"'{source.Name}', but '{sourceTool.Name}' does not produce it."
            });
        }

        // Reading a value from a step that is not guaranteed to have run first is the
        // defect this whole class exists to catch: it usually works in testing, because
        // the steps happen to be ordered, and fails once the graph is edited.
        if (ancestorsByStep.TryGetValue(step.Id, out var ancestors) && !ancestors.Contains(binding.StepId))
        {
            issues.Add(new ValidationIssue
            {
                Code = "CND009",
                StepId = step.Id,
                Message =
                    $"Parameter '{parameterName}' reads from step '{source.Name}', which is not upstream of " +
                    $"'{step.Name}'. Connect them so the value is available when this step runs."
            });
        }
    }

    private static void ValidateForEach(
        WorkflowStep step,
        IReadOnlyDictionary<string, WorkflowStep> stepsById,
        IReadOnlyDictionary<string, IReadOnlySet<string>> ancestorsByStep,
        IReadOnlyDictionary<string, ToolDefinition> tools,
        List<ValidationIssue> issues)
    {
        if (step.ForEach is not { } spec)
        {
            return;
        }

        if (!stepsById.TryGetValue(spec.SourceStepId, out var source))
        {
            issues.Add(new ValidationIssue
            {
                Code = "CND014",
                StepId = step.Id,
                Message = $"Step '{step.Name}' iterates over step '{spec.SourceStepId}', which does not exist."
            });
            return;
        }

        if (ancestorsByStep.TryGetValue(step.Id, out var ancestors) && !ancestors.Contains(spec.SourceStepId))
        {
            issues.Add(new ValidationIssue
            {
                Code = "CND009",
                StepId = step.Id,
                Message =
                    $"Step '{step.Name}' iterates over '{source.Name}', which is not upstream of it."
            });
        }

        if (!tools.TryGetValue(source.ToolId, out var sourceTool))
        {
            return;
        }

        var output = sourceTool.FindOutput(spec.SourceOutputName);
        if (output is null)
        {
            issues.Add(new ValidationIssue
            {
                Code = "CND014",
                StepId = step.Id,
                Message =
                    $"Step '{step.Name}' iterates over output '{spec.SourceOutputName}' of '{source.Name}', " +
                    $"but '{sourceTool.Name}' does not produce it."
            });
            return;
        }

        if (output.Type != OutputType.Collection)
        {
            issues.Add(new ValidationIssue
            {
                Code = "CND015",
                StepId = step.Id,
                Message =
                    $"Step '{step.Name}' iterates over '{spec.SourceOutputName}', which is a single value. " +
                    "Only collection outputs can be iterated."
            });
        }

        if (spec.MaxParallelism < 1)
        {
            issues.Add(new ValidationIssue
            {
                Code = "CND016",
                StepId = step.Id,
                Message = $"Step '{step.Name}' declares parallelism of {spec.MaxParallelism}; it must be at least 1."
            });
        }
    }
}
