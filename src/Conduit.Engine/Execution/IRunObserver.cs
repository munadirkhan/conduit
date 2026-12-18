using Conduit.Core.Runs;

namespace Conduit.Engine.Execution;

/// <summary>
/// Receives execution events as they happen, so a UI can follow a run live rather than
/// polling for a finished record.
/// </summary>
public interface IRunObserver
{
    Task RunStartedAsync(WorkflowRun run, CancellationToken ct);
    Task StepStartedAsync(WorkflowRun run, StepExecution step, CancellationToken ct);
    Task StepOutputAsync(WorkflowRun run, StepExecution step, ProcessOutputLine line, CancellationToken ct);
    Task StepCompletedAsync(WorkflowRun run, StepExecution step, CancellationToken ct);
    Task RunCompletedAsync(WorkflowRun run, CancellationToken ct);
}

/// <summary>Observer that does nothing, for runs nobody is watching.</summary>
public sealed class NullRunObserver : IRunObserver
{
    public static readonly NullRunObserver Instance = new();

    public Task RunStartedAsync(WorkflowRun run, CancellationToken ct) => Task.CompletedTask;
    public Task StepStartedAsync(WorkflowRun run, StepExecution step, CancellationToken ct) => Task.CompletedTask;
    public Task StepOutputAsync(WorkflowRun run, StepExecution step, ProcessOutputLine line, CancellationToken ct) => Task.CompletedTask;
    public Task StepCompletedAsync(WorkflowRun run, StepExecution step, CancellationToken ct) => Task.CompletedTask;
    public Task RunCompletedAsync(WorkflowRun run, CancellationToken ct) => Task.CompletedTask;
}
