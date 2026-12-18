using Conduit.Core.Nodes;
using Conduit.Data;
using Conduit.Engine;
using Conduit.Server.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Server.Controllers;

/// <summary>
/// The machines that execute workflow stages, and the tool installations recorded on
/// each. A step can only be scheduled onto a node that has registered the application
/// its tool refers to, which is what these routes maintain.
/// </summary>
[ApiController]
[Route("api/nodes")]
[Produces("application/json")]
public sealed class NodesController(ConduitDbContext db, ToolRegistry tools) : ControllerBase
{
    /// <summary>Lists every node with the applications registered on it.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>Every node, ordered by name.</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<NodeResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<NodeResponse>>> List(CancellationToken cancellationToken)
    {
        var nodes = await db.Nodes
            .AsNoTracking()
            .Include(node => node.Applications)
            .OrderBy(node => node.Name)
            .ToListAsync(cancellationToken);

        return Ok(nodes.Select(NodeResponse.From).ToList());
    }

    /// <summary>Returns one node with the applications registered on it.</summary>
    /// <param name="id">The node id.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The node.</returns>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<NodeResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NodeResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var node = await db.Nodes
            .AsNoTracking()
            .Include(entity => entity.Applications)
            .FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

        return node is null ? NodeNotFound(id) : Ok(NodeResponse.From(node));
    }

    /// <summary>
    /// Registers a node. The node starts offline and with no applications: a run is only
    /// scheduled onto it once its agent reports in and its tools are registered.
    /// </summary>
    /// <param name="request">The node to register.</param>
    /// <param name="cancellationToken">Cancels the read and the write.</param>
    /// <returns>The registered node.</returns>
    [HttpPost]
    [ProducesResponseType<NodeResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<NodeResponse>> Register(
        [FromBody] RegisterNodeRequest request,
        CancellationToken cancellationToken)
    {
        var errors = new List<FieldError>();

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors.Add(new FieldError("name", "A node name is required."));
        }

        if (string.IsNullOrWhiteSpace(request.Address))
        {
            errors.Add(new FieldError("address", "A node address is required."));
        }

        if (request.MaxConcurrency < 1)
        {
            errors.Add(new FieldError("maxConcurrency", "A node must accept at least one execution."));
        }

        if (errors.Count > 0)
        {
            return this.InvalidFields(errors);
        }

        var name = request.Name!.Trim();

        if (await db.Nodes.AnyAsync(node => node.Name == name, cancellationToken))
        {
            return Problem(
                detail: $"A node named '{name}' is already registered.",
                statusCode: StatusCodes.Status409Conflict,
                title: "Node name taken.");
        }

        var created = new ExecutionNode
        {
            Name = name,
            Address = request.Address!.Trim(),
            WorkingDirectory = request.WorkingDirectory,
            MaxConcurrency = request.MaxConcurrency
        };

        db.Nodes.Add(created);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = created.Id }, NodeResponse.From(created));
    }

    /// <summary>
    /// Records a tool installation on a node. The version is captured here rather than
    /// derived later: an examiner asked months afterwards to validate a result needs to
    /// know which build produced it, and by then the node may have been upgraded.
    /// </summary>
    /// <param name="id">The node id.</param>
    /// <param name="request">The installation to record.</param>
    /// <param name="cancellationToken">Cancels the read and the write.</param>
    /// <returns>The recorded installation.</returns>
    [HttpPost("{id:guid}/applications")]
    [ProducesResponseType<RegisteredApplicationResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegisteredApplicationResponse>> RegisterApplication(
        Guid id,
        [FromBody] RegisterApplicationRequest request,
        CancellationToken cancellationToken)
    {
        var errors = new List<FieldError>();

        if (string.IsNullOrWhiteSpace(request.ToolId))
        {
            errors.Add(new FieldError("toolId", "A tool id is required."));
        }

        if (string.IsNullOrWhiteSpace(request.ExecutablePath))
        {
            errors.Add(new FieldError("executablePath", "An executable path is required."));
        }

        if (errors.Count > 0)
        {
            return this.InvalidFields(errors);
        }

        // Tracked: the node's application collection is about to be written to.
        var node = await db.Nodes
            .Include(entity => entity.Applications)
            .FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

        if (node is null)
        {
            return NodeNotFound(id);
        }

        var tool = tools.Find(request.ToolId!);
        if (tool is null)
        {
            return Problem(
                detail: $"No tool with id '{request.ToolId}' is registered.",
                statusCode: StatusCodes.Status404NotFound,
                title: "Tool not found.");
        }

        // Matched case-insensitively, as the node itself matches tool ids when deciding
        // what it can run. The catalogue's spelling of the id is the one stored.
        if (node.Application(tool.Id) is not null)
        {
            return Problem(
                detail: $"Tool '{tool.Id}' is already registered on node '{node.Name}'.",
                statusCode: StatusCodes.Status409Conflict,
                title: "Application already registered.");
        }

        var application = new RegisteredApplication
        {
            NodeId = node.Id,
            ToolId = tool.Id,
            ExecutablePath = request.ExecutablePath!,
            Version = string.IsNullOrWhiteSpace(request.Version) ? "unknown" : request.Version
        };

        node.Applications.Add(application);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(Get),
            new { id = node.Id },
            RegisteredApplicationResponse.From(application));
    }

    /// <summary>
    /// Removes a node and the application registrations that hang off it. Runs already
    /// recorded against the node keep the node name they captured at execution time.
    /// </summary>
    /// <param name="id">The node id.</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns>No content when the node was deleted.</returns>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await db.Nodes
            .Where(node => node.Id == id)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted > 0 ? NoContent() : NodeNotFound(id);
    }

    private ObjectResult NodeNotFound(Guid id) =>
        Problem(
            detail: $"No node with id '{id}' exists.",
            statusCode: StatusCodes.Status404NotFound,
            title: "Node not found.");
}
