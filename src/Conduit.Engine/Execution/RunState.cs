using System.Collections.Concurrent;
using Conduit.Core.Runs;
using Conduit.Core.Workflows;

namespace Conduit.Engine.Execution;

/// <summary>
/// What a run has learned so far: how each step finished and what each one produced.
/// Steps inside a stage execute concurrently, so every accessor is thread-safe.
/// </summary>
internal sealed class RunState
{
    private readonly ConcurrentDictionary<string, ExecutionStatus> _statuses = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, IReadOnlyList<string>> _outputs = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _inputs;

    public RunState(WorkflowDefinition workflow, IReadOnlyDictionary<string, string> suppliedInputs)
    {
        _inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        // A declared default applies only where the operator supplied nothing.
        foreach (var input in workflow.Inputs.Where(i => i.Default is not null))
        {
            _inputs[input.Name] = input.Default!;
        }

        foreach (var (key, value) in suppliedInputs)
        {
            _inputs[key] = value;
        }
    }

    public ExecutionStatus StatusOf(string stepId) =>
        _statuses.TryGetValue(stepId, out var status) ? status : ExecutionStatus.Pending;

    public void SetStatus(string stepId, ExecutionStatus status) => _statuses[stepId] = status;

    public string? GetInput(string name) => _inputs.GetValueOrDefault(name);

    public IReadOnlyList<string>? GetOutput(string stepId, string outputName) =>
        _outputs.GetValueOrDefault(Key(stepId, outputName));

    public void SetOutput(string stepId, string outputName, IReadOnlyList<string> values) =>
        _outputs[Key(stepId, outputName)] = values;

    private static string Key(string stepId, string outputName) => $"{stepId}\u0000{outputName}";
}
