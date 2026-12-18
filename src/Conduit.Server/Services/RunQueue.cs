using System.Threading.Channels;

namespace Conduit.Server.Services;

/// <summary>A request to execute a workflow, waiting to be picked up by a worker.</summary>
public sealed record QueuedRun
{
    public required Guid RunId { get; init; }
    public required string WorkflowId { get; init; }
    public required Dictionary<string, string> Inputs { get; init; }
    public bool DryRun { get; init; }
    public string? CaseNumber { get; init; }
    public string StartedBy { get; init; } = "operator";
    public CancellationTokenSource Cancellation { get; init; } = new();
}

/// <summary>
/// Hands queued runs to the background worker.
/// </summary>
/// <remarks>
/// Submitting a run returns as soon as it is queued rather than when it finishes, so an
/// HTTP request does not sit open for the hours a real processing job can take. The
/// queue is bounded: if work arrives faster than it can be executed, the producer waits
/// instead of the process growing without limit.
/// </remarks>
public sealed class RunQueue
{
    private readonly Channel<QueuedRun> _channel =
        Channel.CreateBounded<QueuedRun>(new BoundedChannelOptions(capacity: 256)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false
        });

    public ValueTask EnqueueAsync(QueuedRun run, CancellationToken ct = default) =>
        _channel.Writer.WriteAsync(run, ct);

    public IAsyncEnumerable<QueuedRun> ReadAllAsync(CancellationToken ct) =>
        _channel.Reader.ReadAllAsync(ct);
}
