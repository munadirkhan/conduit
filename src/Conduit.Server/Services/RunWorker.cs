using Conduit.Core.Nodes;
using Conduit.Core.Runs;
using Conduit.Data;
using Conduit.Engine;
using Conduit.Engine.Execution;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Server.Services;

/// <summary>
/// Drains the run queue and executes each run.
/// </summary>
/// <remarks>
/// Executing on a background service rather than inside the request that started the run
/// is what lets a workflow outlive the browser tab that launched it — which is the whole
/// point of unattended processing.
/// </remarks>
public sealed class RunWorker(
    RunQueue queue,
    RunService runs,
    RunBroadcaster broadcaster,
    ToolRegistry tools,
    IServiceScopeFactory scopeFactory,
    ILogger<RunWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var queued in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessAsync(queued, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // One bad run must never take the worker down; the queue has to keep
                // draining or every later run silently stops.
                logger.LogError(ex, "Run {RunId} failed unexpectedly", queued.RunId);
                await PersistFailureAsync(queued, ex.Message, stoppingToken);
            }
            finally
            {
                runs.Complete(queued.RunId);
            }
        }
    }

    private async Task ProcessAsync(QueuedRun queued, CancellationToken stoppingToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ConduitDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<WorkflowStore>();

        var definition = await store.GetAsync(queued.WorkflowId, stoppingToken);
        if (definition is null)
        {
            await PersistFailureAsync(queued, $"Workflow '{queued.WorkflowId}' no longer exists.", stoppingToken);
            return;
        }

        var nodes = await db.Nodes
            .AsNoTracking()
            .Include(n => n.Applications)
            .Where(n => n.Status != NodeStatus.Offline)
            .ToListAsync(stoppingToken);

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(
            stoppingToken, queued.Cancellation.Token);

        var executor = new WorkflowExecutor(tools, new ProcessRunner());

        var request = new ExecutionRequest
        {
            Workflow = definition,
            Nodes = nodes,
            Inputs = queued.Inputs,
            DryRun = queued.DryRun,
            StartedBy = queued.StartedBy,
            CaseNumber = queued.CaseNumber
        };

        logger.LogInformation("Executing run {RunId} ({Workflow}) across {NodeCount} node(s)",
            queued.RunId, definition.Name, nodes.Count);

        var run = await executor.ExecuteAsync(request, broadcaster, linked.Token);

        // The executor mints its own id; align it with the one already handed to the
        // caller so links created before execution started still resolve.
        run.Id = queued.RunId;
        foreach (var step in run.Steps)
        {
            step.RunId = queued.RunId;
        }

        runs.Replace(run);

        db.Runs.Add(run);
        await db.SaveChangesAsync(stoppingToken);

        logger.LogInformation("Run {RunId} finished as {Status} in {Duration}",
            run.Id, run.Status, run.Duration);
    }

    private async Task PersistFailureAsync(QueuedRun queued, string reason, CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ConduitDbContext>();

            db.Runs.Add(new WorkflowRun
            {
                Id = queued.RunId,
                WorkflowId = queued.WorkflowId,
                WorkflowName = queued.WorkflowId,
                Status = ExecutionStatus.Failed,
                FailureReason = reason,
                DryRun = queued.DryRun,
                StartedAt = DateTimeOffset.UtcNow,
                CompletedAt = DateTimeOffset.UtcNow,
                Inputs = queued.Inputs
            });

            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not record the failure of run {RunId}", queued.RunId);
        }
    }
}
