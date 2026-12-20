using Conduit.Core.Nodes;
using Conduit.Core.Runs;
using Conduit.Engine;
using Conduit.Engine.Execution;
using Conduit.Engine.Tests.Fixtures;

namespace Conduit.Engine.Tests;

public class WorkflowExecutorTests
{
    /// <summary>
    /// Collects what an observer is told, which is all a live view ever sees.
    /// </summary>
    private sealed class RecordingObserver : IRunObserver
    {
        public List<Guid> RunIds { get; } = [];
        public List<Guid> StepRunIds { get; } = [];

        public Task RunStartedAsync(WorkflowRun run, CancellationToken ct)
        {
            RunIds.Add(run.Id);
            return Task.CompletedTask;
        }

        public Task RunCompletedAsync(WorkflowRun run, CancellationToken ct)
        {
            RunIds.Add(run.Id);
            return Task.CompletedTask;
        }

        public Task StepStartedAsync(WorkflowRun run, StepExecution step, CancellationToken ct)
        {
            StepRunIds.Add(run.Id);
            return Task.CompletedTask;
        }

        public Task StepCompletedAsync(WorkflowRun run, StepExecution step, CancellationToken ct)
        {
            StepRunIds.Add(run.Id);
            return Task.CompletedTask;
        }

        public Task StepOutputAsync(WorkflowRun run, StepExecution step, ProcessOutputLine line, CancellationToken ct) =>
            Task.CompletedTask;
    }

    private static ExecutionNode LocalNode(params string[] toolIds) => new()
    {
        Name = "local",
        Address = "localhost",
        Status = NodeStatus.Idle,
        Applications = [.. toolIds.Select(id => new RegisteredApplication
        {
            ToolId = id,
            ExecutablePath = $@"C:\tools\{id}.exe"
        })]
    };

    private static (WorkflowExecutor Executor, ExecutionRequest Request) Arrange(Guid? runId)
    {
        var tools = new ToolRegistry([TestTools.Scanner, TestTools.Reporter]);
        var workflow = WorkflowBuilder.New().Chain("a", "b").Build();

        return (new WorkflowExecutor(tools, new ProcessRunner()), new ExecutionRequest
        {
            RunId = runId,
            Workflow = workflow,
            Nodes = [LocalNode(TestTools.ScannerId, TestTools.ReporterId)],
            DryRun = true
        });
    }

    [Fact]
    public async Task ExecuteAsync_WithSuppliedRunId_ReportsThatIdToTheObserver()
    {
        // The caller hands this id to the browser before the run is queued, so every
        // event the observer sees has to carry it. When it did not, a live view filtering
        // on the id it was given discarded every update and sat on "queued" forever.
        var expected = Guid.CreateVersion7();
        var (executor, request) = Arrange(expected);
        var observer = new RecordingObserver();

        var run = await executor.ExecuteAsync(request, observer, CancellationToken.None);

        Assert.Equal(expected, run.Id);
        Assert.NotEmpty(observer.RunIds);
        Assert.All(observer.RunIds, id => Assert.Equal(expected, id));
        Assert.NotEmpty(observer.StepRunIds);
        Assert.All(observer.StepRunIds, id => Assert.Equal(expected, id));
    }

    [Fact]
    public async Task ExecuteAsync_WithoutRunId_MintsOneAndUsesItThroughout()
    {
        var (executor, request) = Arrange(runId: null);
        var observer = new RecordingObserver();

        var run = await executor.ExecuteAsync(request, observer, CancellationToken.None);

        Assert.NotEqual(Guid.Empty, run.Id);
        Assert.All(observer.RunIds, id => Assert.Equal(run.Id, id));
        Assert.All(observer.StepRunIds, id => Assert.Equal(run.Id, id));
    }

    [Fact]
    public async Task ExecuteAsync_StampsEveryStepExecutionWithTheRunId()
    {
        var expected = Guid.CreateVersion7();
        var (executor, request) = Arrange(expected);

        var run = await executor.ExecuteAsync(request, observer: null, CancellationToken.None);

        Assert.NotEmpty(run.Steps);
        Assert.All(run.Steps, step => Assert.Equal(expected, step.RunId));
    }
}
