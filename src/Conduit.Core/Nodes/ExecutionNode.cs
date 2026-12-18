namespace Conduit.Core.Nodes;

/// <summary>
/// A machine that executes workflow stages. Conduit follows the convention used by
/// commercial forensic orchestration, where a "node" is a worker host with an agent on
/// it rather than a vertex in the workflow graph. Graph vertices are steps; nodes are
/// the hardware the steps land on.
/// </summary>
public sealed class ExecutionNode
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public required string Name { get; set; }

    /// <summary>Hostname or address of the agent. "localhost" for the built-in local agent.</summary>
    public required string Address { get; set; }

    /// <summary>Directory the agent uses for scratch output on that host.</summary>
    public string WorkingDirectory { get; set; } = string.Empty;

    public NodeStatus Status { get; set; } = NodeStatus.Offline;
    public DateTimeOffset? LastSeenAt { get; set; }

    /// <summary>
    /// Tools installed on this node. A step can only be scheduled onto a node that has
    /// registered the application its tool refers to.
    /// </summary>
    public List<RegisteredApplication> Applications { get; set; } = [];

    /// <summary>Concurrent stage executions this node will accept.</summary>
    public int MaxConcurrency { get; set; } = 2;

    public bool CanRun(string toolId) =>
        Applications.Any(a => string.Equals(a.ToolId, toolId, StringComparison.OrdinalIgnoreCase));

    public RegisteredApplication? Application(string toolId) =>
        Applications.FirstOrDefault(a => string.Equals(a.ToolId, toolId, StringComparison.OrdinalIgnoreCase));
}

public enum NodeStatus
{
    Offline,
    Idle,
    Busy,
    Draining
}

/// <summary>
/// One tool installation on one node. The version is recorded per node, not per tool,
/// because two nodes in the same lab routinely run different builds — and an examiner
/// asked to validate a result months later needs to know which build produced it.
/// </summary>
public sealed class RegisteredApplication
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid NodeId { get; set; }

    public required string ToolId { get; set; }

    /// <summary>Absolute path to the executable on that node.</summary>
    public required string ExecutablePath { get; set; }

    /// <summary>
    /// Build identifier recorded at registration. Written into every run detail so a
    /// finding can be traced to the exact software that produced it.
    /// </summary>
    public string Version { get; set; } = "unknown";

    public DateTimeOffset RegisteredAt { get; set; } = DateTimeOffset.UtcNow;
}
