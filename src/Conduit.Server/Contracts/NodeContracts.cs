using Conduit.Core.Nodes;

namespace Conduit.Server.Contracts;

/// <summary>A request to register an execution node.</summary>
public sealed record RegisterNodeRequest
{
    /// <summary>Name the node is addressed by. Required and unique across the installation.</summary>
    public string? Name { get; init; }

    /// <summary>Hostname or address of the agent. Required; "localhost" for the local agent.</summary>
    public string? Address { get; init; }

    /// <summary>Directory the agent uses for scratch output on that host.</summary>
    public string WorkingDirectory { get; init; } = string.Empty;

    /// <summary>Concurrent stage executions this node will accept.</summary>
    public int MaxConcurrency { get; init; } = 2;
}

/// <summary>A request to record a tool installation on a node.</summary>
public sealed record RegisterApplicationRequest
{
    /// <summary>Id of a registered tool. Required.</summary>
    public string? ToolId { get; init; }

    /// <summary>Absolute path to the executable on that node. Required.</summary>
    public string? ExecutablePath { get; init; }

    /// <summary>
    /// Build identifier recorded at registration and written into every run detail, so a
    /// finding can be traced to the exact software that produced it.
    /// </summary>
    public string Version { get; init; } = "unknown";
}

/// <summary>An execution node and the tools installed on it.</summary>
/// <param name="Id">Node id.</param>
/// <param name="Name">Name the node is addressed by.</param>
/// <param name="Address">Hostname or address of the agent.</param>
/// <param name="WorkingDirectory">Scratch directory on that host.</param>
/// <param name="Status">Last known status.</param>
/// <param name="LastSeenAt">When the agent last reported in, null if never.</param>
/// <param name="MaxConcurrency">Concurrent stage executions the node will accept.</param>
/// <param name="Applications">Tools registered on this node.</param>
public sealed record NodeResponse(
    Guid Id,
    string Name,
    string Address,
    string WorkingDirectory,
    NodeStatus Status,
    DateTimeOffset? LastSeenAt,
    int MaxConcurrency,
    IReadOnlyList<RegisteredApplicationResponse> Applications)
{
    /// <summary>Projects a node and its applications onto the response shape.</summary>
    /// <param name="node">The node to project.</param>
    /// <returns>The response.</returns>
    public static NodeResponse From(ExecutionNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return new NodeResponse(
            node.Id,
            node.Name,
            node.Address,
            node.WorkingDirectory,
            node.Status,
            node.LastSeenAt,
            node.MaxConcurrency,
            [.. node.Applications
                .OrderBy(a => a.ToolId, StringComparer.OrdinalIgnoreCase)
                .Select(RegisteredApplicationResponse.From)]);
    }
}

/// <summary>One tool installation on one node.</summary>
/// <param name="Id">Registration id.</param>
/// <param name="ToolId">Id of the registered tool.</param>
/// <param name="ExecutablePath">Absolute path to the executable on that node.</param>
/// <param name="Version">Build identifier recorded at registration.</param>
/// <param name="RegisteredAt">When the installation was recorded.</param>
public sealed record RegisteredApplicationResponse(
    Guid Id,
    string ToolId,
    string ExecutablePath,
    string Version,
    DateTimeOffset RegisteredAt)
{
    /// <summary>Projects an installation onto the response shape.</summary>
    /// <param name="application">The installation to project.</param>
    /// <returns>The response.</returns>
    public static RegisteredApplicationResponse From(RegisteredApplication application)
    {
        ArgumentNullException.ThrowIfNull(application);

        return new RegisteredApplicationResponse(
            application.Id,
            application.ToolId,
            application.ExecutablePath,
            application.Version,
            application.RegisteredAt);
    }
}
