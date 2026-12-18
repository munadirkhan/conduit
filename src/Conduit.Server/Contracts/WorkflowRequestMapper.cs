using Conduit.Core.Workflows;

namespace Conduit.Server.Contracts;

/// <summary>A rejected field, named the way it appears in the request body.</summary>
/// <param name="Field">Dotted path to the offending member, e.g. <c>steps[0].toolId</c>.</param>
/// <param name="Message">What is wrong with it.</param>
public sealed record FieldError(string Field, string Message);

/// <summary>
/// Turns a <see cref="SaveWorkflowRequest"/> into a <see cref="WorkflowDefinition"/>.
/// </summary>
/// <remarks>
/// The request shape is deliberately separate from the domain record so that a client
/// cannot post a half-built definition straight into storage: required members arrive
/// nullable, are checked here, and only a complete definition is ever constructed. The
/// graph-level checks (unknown tools, dangling edges, cycles) stay in
/// <c>WorkflowValidator</c>; this only covers what has to be true before a definition
/// can be built at all.
/// </remarks>
public static class WorkflowRequestMapper
{
    /// <summary>
    /// Builds a definition under the given id, or reports the fields that prevented it.
    /// </summary>
    /// <param name="id">Workflow id taken from the route.</param>
    /// <param name="request">The posted body.</param>
    /// <param name="definition">The constructed definition when mapping succeeded.</param>
    /// <param name="errors">The fields that failed, empty when mapping succeeded.</param>
    /// <returns><see langword="true"/> when a definition was built.</returns>
    public static bool TryMap(
        string id,
        SaveWorkflowRequest request,
        out WorkflowDefinition? definition,
        out IReadOnlyList<FieldError> errors)
    {
        ArgumentNullException.ThrowIfNull(request);

        var found = new List<FieldError>();
        definition = null;

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            found.Add(new FieldError("name", "A workflow name is required."));
        }

        var steps = new List<WorkflowStep>(request.Steps.Count);
        for (var i = 0; i < request.Steps.Count; i++)
        {
            var step = MapStep(request.Steps[i], $"steps[{i}]", found);
            if (step is not null)
            {
                steps.Add(step);
            }
        }

        var edges = new List<WorkflowEdge>(request.Edges.Count);
        for (var i = 0; i < request.Edges.Count; i++)
        {
            var edge = request.Edges[i];
            var path = $"edges[{i}]";

            if (string.IsNullOrWhiteSpace(edge.FromStepId))
            {
                found.Add(new FieldError($"{path}.fromStepId", "An edge must name the step it starts at."));
            }

            if (string.IsNullOrWhiteSpace(edge.ToStepId))
            {
                found.Add(new FieldError($"{path}.toStepId", "An edge must name the step it ends at."));
            }

            if (!string.IsNullOrWhiteSpace(edge.FromStepId) && !string.IsNullOrWhiteSpace(edge.ToStepId))
            {
                edges.Add(new WorkflowEdge
                {
                    FromStepId = edge.FromStepId,
                    ToStepId = edge.ToStepId,
                    Condition = edge.Condition
                });
            }
        }

        var inputs = new List<WorkflowInput>(request.Inputs.Count);
        for (var i = 0; i < request.Inputs.Count; i++)
        {
            var input = request.Inputs[i];
            if (string.IsNullOrWhiteSpace(input.Name))
            {
                found.Add(new FieldError($"inputs[{i}].name", "A workflow input must be named."));
                continue;
            }

            inputs.Add(new WorkflowInput
            {
                Name = input.Name,
                Description = input.Description,
                Default = input.Default,
                Required = input.Required
            });
        }

        errors = found;
        if (found.Count > 0)
        {
            return false;
        }

        definition = new WorkflowDefinition
        {
            Id = id,
            Name = request.Name!,
            Description = request.Description,
            Steps = steps,
            Edges = edges,
            Inputs = inputs
        };

        return true;
    }

    private static WorkflowStep? MapStep(WorkflowStepRequest request, string path, List<FieldError> errors)
    {
        var before = errors.Count;

        if (string.IsNullOrWhiteSpace(request.Id))
        {
            errors.Add(new FieldError($"{path}.id", "A step id is required."));
        }

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors.Add(new FieldError($"{path}.name", "A step name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.ToolId))
        {
            errors.Add(new FieldError($"{path}.toolId", "A step must name the tool it drives."));
        }

        var arguments = new Dictionary<string, ArgumentBinding>(StringComparer.Ordinal);
        foreach (var (parameter, binding) in request.Arguments)
        {
            var argumentPath = $"{path}.arguments.{parameter}";

            if (string.IsNullOrWhiteSpace(parameter))
            {
                errors.Add(new FieldError($"{path}.arguments", "A parameter name may not be blank."));
                continue;
            }

            var mapped = MapBinding(binding, argumentPath, errors);
            if (mapped is not null)
            {
                arguments[parameter] = mapped;
            }
        }

        ForEachSpec? forEach = null;
        if (request.ForEach is { } spec)
        {
            if (string.IsNullOrWhiteSpace(spec.SourceStepId))
            {
                errors.Add(new FieldError(
                    $"{path}.forEach.sourceStepId", "A ForEach must name the step producing the collection."));
            }

            if (string.IsNullOrWhiteSpace(spec.SourceOutputName))
            {
                errors.Add(new FieldError(
                    $"{path}.forEach.sourceOutputName", "A ForEach must name the collection output to iterate."));
            }

            if (spec.MaxParallelism < 1)
            {
                errors.Add(new FieldError(
                    $"{path}.forEach.maxParallelism", "Parallelism must be at least 1."));
            }

            if (!string.IsNullOrWhiteSpace(spec.SourceStepId) && !string.IsNullOrWhiteSpace(spec.SourceOutputName))
            {
                forEach = new ForEachSpec
                {
                    SourceStepId = spec.SourceStepId,
                    SourceOutputName = spec.SourceOutputName,
                    MaxParallelism = Math.Max(1, spec.MaxParallelism)
                };
            }
        }

        if (request.TimeoutSeconds <= 0)
        {
            errors.Add(new FieldError($"{path}.timeoutSeconds", "A timeout must be greater than zero seconds."));
        }

        if (request.Retry is { } retry && retry.MaxAttempts < 1)
        {
            errors.Add(new FieldError($"{path}.retry.maxAttempts", "Attempts must be at least 1."));
        }

        if (errors.Count != before)
        {
            return null;
        }

        return new WorkflowStep
        {
            Id = request.Id!,
            Name = request.Name!,
            ToolId = request.ToolId!,
            Arguments = arguments,
            ForEach = forEach,
            Retry = request.Retry is { } policy
                ? new RetryPolicy { MaxAttempts = policy.MaxAttempts, DelaySeconds = policy.DelaySeconds }
                : RetryPolicy.None,
            ContinueOnError = request.ContinueOnError,
            TimeoutSeconds = request.TimeoutSeconds,
            CanvasX = request.CanvasX,
            CanvasY = request.CanvasY
        };
    }

    private static ArgumentBinding? MapBinding(ArgumentBindingRequest request, string path, List<FieldError> errors)
    {
        switch (request.Kind?.Trim().ToLowerInvariant())
        {
            case "literal":
                if (request.Value is null)
                {
                    errors.Add(new FieldError($"{path}.value", "A literal binding needs a value."));
                    return null;
                }

                return new LiteralBinding(request.Value);

            case "stepoutput":
                if (string.IsNullOrWhiteSpace(request.StepId) || string.IsNullOrWhiteSpace(request.OutputName))
                {
                    errors.Add(new FieldError(
                        path, "A stepOutput binding needs both stepId and outputName."));
                    return null;
                }

                return new StepOutputBinding(request.StepId, request.OutputName);

            case "loopitem":
                return new LoopItemBinding();

            case "input":
                if (string.IsNullOrWhiteSpace(request.InputName))
                {
                    errors.Add(new FieldError($"{path}.inputName", "An input binding needs an inputName."));
                    return null;
                }

                return new WorkflowInputBinding(request.InputName);

            default:
                errors.Add(new FieldError(
                    $"{path}.kind",
                    "Binding kind must be one of: literal, stepOutput, loopItem, input."));
                return null;
        }
    }
}
