using Conduit.Core.Validation;
using Conduit.Core.Workflows;
using Conduit.Engine;
using Conduit.Engine.Planning;
using Conduit.Server.Contracts;
using Conduit.Server.Services;
using Microsoft.AspNetCore.Mvc;

namespace Conduit.Server.Controllers;

/// <summary>
/// Stored workflow definitions, and the two read-only analyses — validation and
/// planning — that a designer runs against one before anything is executed.
/// </summary>
[ApiController]
[Route("api/workflows")]
[Produces("application/json")]
public sealed class WorkflowsController(WorkflowStore store, ToolRegistry tools) : ControllerBase
{
    // Both are stateless: every call works entirely in locals, so one shared instance
    // serves concurrent requests.
    private static readonly WorkflowValidator Validator = new();
    private static readonly ExecutionPlanner Planner = new();

    /// <summary>Lists every stored workflow, without its graph.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>One summary per workflow, ordered by name.</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<WorkflowSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<WorkflowSummaryResponse>>> List(
        CancellationToken cancellationToken)
    {
        var stored = await store.ListAsync(cancellationToken);

        var summaries = new List<WorkflowSummaryResponse>(stored.Count);
        foreach (var workflow in stored)
        {
            summaries.Add(new WorkflowSummaryResponse(
                workflow.Id,
                workflow.Name,
                workflow.Description,
                WorkflowStore.Deserialize(workflow).Steps.Count,
                workflow.Revision,
                workflow.UpdatedAt));
        }

        return Ok(summaries);
    }

    /// <summary>Returns one workflow's full definition.</summary>
    /// <param name="id">The workflow id.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The stored definition.</returns>
    [HttpGet("{id}")]
    [ProducesResponseType<WorkflowDefinition>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkflowDefinition>> Get(string id, CancellationToken cancellationToken)
    {
        var definition = await store.GetAsync(id, cancellationToken);

        return definition is null
            ? Problem(
                detail: $"No workflow with id '{id}' exists.",
                statusCode: StatusCodes.Status404NotFound,
                title: "Workflow not found.")
            : Ok(definition);
    }

    /// <summary>
    /// Creates or replaces a workflow under the given id. The definition is validated
    /// first, so an invalid graph is rejected rather than stored and discovered later by
    /// a run that fails halfway through.
    /// </summary>
    /// <param name="id">The workflow id. The body's contents are stored under this id.</param>
    /// <param name="request">The definition to store.</param>
    /// <param name="cancellationToken">Cancels the read and the write.</param>
    /// <returns>The stored definition.</returns>
    [HttpPut("{id}")]
    [ProducesResponseType<WorkflowDefinition>(StatusCodes.Status200OK)]
    [ProducesResponseType<WorkflowDefinition>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<WorkflowDefinition>> Save(
        string id,
        [FromBody] SaveWorkflowRequest request,
        CancellationToken cancellationToken)
    {
        if (!WorkflowRequestMapper.TryMap(id, request, out var definition, out var fieldErrors))
        {
            return this.InvalidFields(fieldErrors);
        }

        var validation = Validator.Validate(definition!, tools.Tools);
        if (!validation.IsValid)
        {
            return this.InvalidWorkflow(validation);
        }

        var existing = await store.GetStoredAsync(id, cancellationToken);
        await store.SaveAsync(definition!, cancellationToken);

        return existing is null
            ? CreatedAtAction(nameof(Get), new { id }, definition)
            : Ok(definition);
    }

    /// <summary>Deletes a workflow. Runs already recorded against it are left alone.</summary>
    /// <param name="id">The workflow id.</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns>No content when the workflow was deleted.</returns>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Delete(string id, CancellationToken cancellationToken) =>
        await store.DeleteAsync(id, cancellationToken)
            ? NoContent()
            : Problem(
                detail: $"No workflow with id '{id}' exists.",
                statusCode: StatusCodes.Status404NotFound,
                title: "Workflow not found.");

    /// <summary>
    /// Checks a stored workflow against the tool catalogue and reports every problem
    /// found, including the warnings that do not block a run.
    /// </summary>
    /// <param name="id">The workflow id.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>Every issue found in the definition.</returns>
    [HttpPost("{id}/validate")]
    [ProducesResponseType<ValidationResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ValidationResult>> Validate(string id, CancellationToken cancellationToken)
    {
        var definition = await store.GetAsync(id, cancellationToken);

        return definition is null
            ? Problem(
                detail: $"No workflow with id '{id}' exists.",
                statusCode: StatusCodes.Status404NotFound,
                title: "Workflow not found.")
            : Ok(Validator.Validate(definition, tools.Tools));
    }

    /// <summary>
    /// Orders a stored workflow's steps into execution stages. A workflow containing a
    /// cycle still returns a plan: the steps that could be ordered are listed, and the
    /// ones inside the cycle are named separately.
    /// </summary>
    /// <param name="id">The workflow id.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The execution plan.</returns>
    [HttpPost("{id}/plan")]
    [ProducesResponseType<ExecutionPlanResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExecutionPlanResponse>> Plan(string id, CancellationToken cancellationToken)
    {
        var definition = await store.GetAsync(id, cancellationToken);
        if (definition is null)
        {
            return Problem(
                detail: $"No workflow with id '{id}' exists.",
                statusCode: StatusCodes.Status404NotFound,
                title: "Workflow not found.");
        }

        var plan = Planner.Plan(definition);

        var steps = plan.Steps
            .Select(planned => new PlannedStepResponse(
                planned.Step.Id,
                planned.Step.Name,
                planned.Stage,
                [.. planned.Incoming
                    .Select(edge => edge.FromStepId)
                    .Distinct(StringComparer.Ordinal)
                    .Order(StringComparer.Ordinal)]))
            .ToList();

        return Ok(new ExecutionPlanResponse(steps, plan.StageCount, plan.CyclicStepIds));
    }
}
