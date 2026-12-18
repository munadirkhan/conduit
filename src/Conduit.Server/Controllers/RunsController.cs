using Conduit.Core.Runs;
using Conduit.Engine;
using Conduit.Engine.Planning;
using Conduit.Server.Contracts;
using Conduit.Server.Services;
using Microsoft.AspNetCore.Mvc;

namespace Conduit.Server.Controllers;

/// <summary>
/// Starts workflow runs and reports on them. Starting a run returns as soon as it is
/// queued: a real processing job runs for hours, so the HTTP request does not wait for
/// it and the client follows the returned id instead.
/// </summary>
[ApiController]
[Route("api/runs")]
[Produces("application/json")]
public sealed class RunsController(
    RunService runs,
    WorkflowStore workflows,
    ToolRegistry tools) : ControllerBase
{
    /// <summary>Largest number of historical runs one request will return.</summary>
    private const int MaxCount = 200;

    private static readonly WorkflowValidator Validator = new();

    /// <summary>
    /// Queues a run of a stored workflow. The workflow is validated against the tool
    /// catalogue first, and every required input without a default must be supplied.
    /// </summary>
    /// <param name="request">Which workflow to run and with what inputs.</param>
    /// <param name="cancellationToken">Cancels the read and the enqueue.</param>
    /// <returns>The id of the queued run, with a Location header pointing at it.</returns>
    [HttpPost]
    [ProducesResponseType<StartRunResponse>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<StartRunResponse>> Start(
        [FromBody] StartRunRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.WorkflowId))
        {
            return this.InvalidField("workflowId", "A workflow id is required.");
        }

        var stored = await workflows.GetStoredAsync(request.WorkflowId, cancellationToken);
        if (stored is null)
        {
            return this.InvalidField(
                "workflowId", $"No workflow with id '{request.WorkflowId}' exists.");
        }

        var definition = WorkflowStore.Deserialize(stored);

        var validation = Validator.Validate(definition, tools.Tools);
        if (!validation.IsValid)
        {
            return this.InvalidWorkflow(validation);
        }

        // Run state is keyed case-insensitively by the engine, so the submitted bag is
        // normalised here rather than producing a miss on a differently-cased key.
        var inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in request.Inputs)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return this.InvalidField("inputs", "An input name may not be blank.");
            }

            inputs[name] = value;
        }

        var missing = definition.Inputs
            .Where(input => input.Required
                            && input.Default is null
                            && (!inputs.TryGetValue(input.Name, out var supplied)
                                || string.IsNullOrWhiteSpace(supplied)))
            .Select(input => new FieldError(
                $"inputs.{input.Name}",
                $"Workflow input '{input.Name}' is required and has no default."))
            .ToList();

        if (missing.Count > 0)
        {
            return this.InvalidFields(missing);
        }

        // The name is carried alongside the id so run history stays readable after the
        // workflow is renamed or deleted. It has to come from the stored definition:
        // passing the id twice would label every run with its own identifier.
        var runId = await runs.StartAsync(
            stored.Id,
            definition.Name,
            inputs,
            request.DryRun,
            request.CaseNumber,
            StartedBy(),
            cancellationToken);

        return AcceptedAtAction(
            nameof(Get),
            new { id = runId },
            new StartRunResponse(runId, stored.Id, definition.Name, request.DryRun));
    }

    /// <summary>
    /// Lists recent runs, newest first. In-flight runs are not in the database yet and
    /// are merged in at the top, so the response may hold slightly more than
    /// <paramref name="count"/> rows.
    /// </summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <param name="count">How many historical runs to return. Clamped to 1-200.</param>
    /// <returns>One summary per run.</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<RunSummaryResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RunSummaryResponse>>> List(
        CancellationToken cancellationToken,
        [FromQuery] int count = 25)
    {
        var recent = await runs.RecentAsync(Math.Clamp(count, 1, MaxCount), cancellationToken);

        return Ok(recent.Select(RunSummaryResponse.From).ToList());
    }

    /// <summary>
    /// Returns one run and every invocation recorded against it. A run still executing
    /// is served from memory, so partial progress is visible rather than a 404.
    /// </summary>
    /// <param name="id">The run id.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The run, including its steps.</returns>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<WorkflowRun>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WorkflowRun>> Get(Guid id, CancellationToken cancellationToken)
    {
        var run = await runs.GetAsync(id, cancellationToken);

        return run is null
            ? Problem(
                detail: $"No run with id '{id}' exists.",
                statusCode: StatusCodes.Status404NotFound,
                title: "Run not found.")
            : Ok(run);
    }

    /// <summary>
    /// Asks a run to stop. Cancellation is co-operative: the worker stops launching new
    /// invocations and the run settles as cancelled, so a 202 means the request was
    /// registered rather than that the run has already stopped.
    /// </summary>
    /// <param name="id">The run id.</param>
    /// <returns>Accepted when cancellation was requested.</returns>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public ActionResult Cancel(Guid id) =>
        runs.Cancel(id)
            ? Accepted()
            : Problem(
                detail: $"Run '{id}' is not active, so there is nothing to cancel.",
                statusCode: StatusCodes.Status404NotFound,
                title: "Run not cancellable.");

    /// <summary>Names the operator a run is attributed to, falling back when anonymous.</summary>
    private string StartedBy() =>
        User.Identity?.Name is { Length: > 0 } name ? name : "operator";
}
