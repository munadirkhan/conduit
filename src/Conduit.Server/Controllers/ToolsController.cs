using Conduit.Core.Tools;
using Conduit.Engine;
using Microsoft.AspNetCore.Mvc;

namespace Conduit.Server.Controllers;

/// <summary>
/// The catalogue of command-line tools Conduit knows how to drive. The catalogue is
/// fixed for the lifetime of the process, so these routes are read-only: a tool is added
/// by shipping a definition, not by posting one.
/// </summary>
[ApiController]
[Route("api/tools")]
[Produces("application/json")]
public sealed class ToolsController(ToolRegistry registry) : ControllerBase
{
    /// <summary>Lists every registered tool definition.</summary>
    /// <returns>Every definition, ordered by name.</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ToolDefinition>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<ToolDefinition>> List() =>
        Ok(registry.Tools.Values
            .OrderBy(tool => tool.Name, StringComparer.OrdinalIgnoreCase)
            .ToList());

    /// <summary>Returns one tool definition, including its parameters and outputs.</summary>
    /// <param name="id">The tool id, matched case-insensitively.</param>
    /// <returns>The definition.</returns>
    [HttpGet("{id}")]
    [ProducesResponseType<ToolDefinition>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult<ToolDefinition> Get(string id) =>
        registry.Find(id) is { } tool
            ? Ok(tool)
            : Problem(
                detail: $"No tool with id '{id}' is registered.",
                statusCode: StatusCodes.Status404NotFound,
                title: "Tool not found.");
}
