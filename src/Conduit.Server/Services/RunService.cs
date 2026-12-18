using System.Collections.Concurrent;
using Conduit.Core.Runs;
using Conduit.Data;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Server.Services;

/// <summary>
/// Submits runs and answers questions about them.
/// </summary>
/// <remarks>
/// A run that is still executing lives in memory; once it finishes it is written to the
/// database and served from there. Lookups check memory first so a page opened while a
/// run is in flight sees partial progress rather than a 404.
/// </remarks>
public sealed class RunService(
    RunQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<RunService> logger)
{
    private readonly ConcurrentDictionary<Guid, WorkflowRun> _live = new();
    private readonly ConcurrentDictionary<Guid, CancellationTokenSource> _cancellations = new();

    public IReadOnlyCollection<WorkflowRun> LiveRuns => _live.Values.ToList();

    public async Task<Guid> StartAsync(
        string workflowId,
        string workflowName,
        Dictionary<string, string> inputs,
        bool dryRun,
        string? caseNumber,
        string startedBy,
        CancellationToken ct = default)
    {
        var runId = Guid.CreateVersion7();

        // Publish a placeholder before queueing so a client that follows the returned id
        // immediately finds a run to watch instead of racing the worker.
        var placeholder = new WorkflowRun
        {
            Id = runId,
            WorkflowId = workflowId,
            WorkflowName = workflowName,
            DryRun = dryRun,
            Status = ExecutionStatus.Pending,
            Inputs = new Dictionary<string, string>(inputs, StringComparer.OrdinalIgnoreCase)
        };

        _live[runId] = placeholder;

        var queued = new QueuedRun
        {
            RunId = runId,
            WorkflowId = workflowId,
            Inputs = inputs,
            DryRun = dryRun,
            CaseNumber = caseNumber,
            StartedBy = startedBy
        };

        _cancellations[runId] = queued.Cancellation;

        await queue.EnqueueAsync(queued, ct);
        logger.LogInformation("Queued run {RunId} for workflow {WorkflowId} (dry run: {DryRun})",
            runId, workflowId, dryRun);

        return runId;
    }

    public void Replace(WorkflowRun run) => _live[run.Id] = run;

    public void Complete(Guid runId)
    {
        _live.TryRemove(runId, out _);

        if (_cancellations.TryRemove(runId, out var cts))
        {
            cts.Dispose();
        }
    }

    public bool Cancel(Guid runId)
    {
        if (!_cancellations.TryGetValue(runId, out var cts))
        {
            return false;
        }

        cts.Cancel();
        logger.LogInformation("Cancellation requested for run {RunId}", runId);
        return true;
    }

    public async Task<WorkflowRun?> GetAsync(Guid id, CancellationToken ct = default)
    {
        if (_live.TryGetValue(id, out var live))
        {
            return live;
        }

        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ConduitDbContext>();

        return await db.Runs
            .AsNoTracking()
            .Include(r => r.Steps)
            .FirstOrDefaultAsync(r => r.Id == id, ct);
    }

    public async Task<IReadOnlyList<WorkflowRun>> RecentAsync(int count = 25, CancellationToken ct = default)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ConduitDbContext>();

        var persisted = await db.Runs
            .AsNoTracking()
            .Include(r => r.Steps)
            .OrderByDescending(r => r.QueuedAt)
            .Take(count)
            .ToListAsync(ct);

        // In-flight runs are not in the database yet, so merge them in at the top.
        return [.. _live.Values.OrderByDescending(r => r.QueuedAt), .. persisted];
    }
}
