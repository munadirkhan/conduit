using Conduit.Core.Runs;
using Conduit.Engine.Execution;

namespace Conduit.Server.Services;

/// <summary>
/// Fans execution events out to whoever is watching a run.
/// </summary>
/// <remarks>
/// Registered as a singleton and handed to the executor as its observer. Blazor
/// components subscribe for the lifetime of the page, which is why unsubscribing in
/// <c>Dispose</c> matters: a singleton holding a reference to a disposed component keeps
/// the whole circuit alive.
/// </remarks>
public sealed class RunBroadcaster : IRunObserver
{
    public event Action<WorkflowRun>? RunChanged;
    public event Action<WorkflowRun, StepExecution>? StepChanged;
    public event Action<Guid, string, ProcessOutputLine>? OutputReceived;

    public Task RunStartedAsync(WorkflowRun run, CancellationToken ct)
    {
        RunChanged?.Invoke(run);
        return Task.CompletedTask;
    }

    public Task StepStartedAsync(WorkflowRun run, StepExecution step, CancellationToken ct)
    {
        StepChanged?.Invoke(run, step);
        return Task.CompletedTask;
    }

    public Task StepOutputAsync(WorkflowRun run, StepExecution step, ProcessOutputLine line, CancellationToken ct)
    {
        OutputReceived?.Invoke(run.Id, step.Key, line);
        return Task.CompletedTask;
    }

    public Task StepCompletedAsync(WorkflowRun run, StepExecution step, CancellationToken ct)
    {
        StepChanged?.Invoke(run, step);
        return Task.CompletedTask;
    }

    public Task RunCompletedAsync(WorkflowRun run, CancellationToken ct)
    {
        RunChanged?.Invoke(run);
        return Task.CompletedTask;
    }
}
