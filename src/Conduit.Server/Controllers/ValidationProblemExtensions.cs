using Conduit.Core.Validation;
using Conduit.Server.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace Conduit.Server.Controllers;

/// <summary>
/// Builds the 400 responses the controllers share.
/// </summary>
/// <remarks>
/// Every rejection in this API is a <see cref="ValidationProblemDetails"/>, so a client
/// has one shape to parse rather than one per endpoint. Workflow validation issues are
/// carried both in <c>errors</c>, keyed by the step they belong to, and whole in the
/// <c>issues</c> extension, which preserves the stable code and severity the designer
/// needs to pin a message to a node on the canvas.
/// </remarks>
internal static class ValidationProblemExtensions
{
    /// <summary>Rejects a single named field.</summary>
    /// <param name="controller">The controller building the response.</param>
    /// <param name="field">Name of the offending field as it appears in the request.</param>
    /// <param name="message">What is wrong with it.</param>
    /// <returns>A 400 response.</returns>
    public static ActionResult InvalidField(this ControllerBase controller, string field, string message) =>
        controller.InvalidFields([new FieldError(field, message)]);

    /// <summary>Rejects a set of named fields.</summary>
    /// <param name="controller">The controller building the response.</param>
    /// <param name="errors">The fields that failed, which must not be empty.</param>
    /// <returns>A 400 response.</returns>
    public static ActionResult InvalidFields(this ControllerBase controller, IEnumerable<FieldError> errors)
    {
        foreach (var error in errors)
        {
            controller.ModelState.AddModelError(error.Field, error.Message);
        }

        return controller.ValidationProblem(new ValidationProblemDetails(controller.ModelState)
        {
            Title = "One or more fields are not valid.",
            Status = StatusCodes.Status400BadRequest
        });
    }

    /// <summary>Rejects a workflow that failed graph validation.</summary>
    /// <param name="controller">The controller building the response.</param>
    /// <param name="result">The validation result, which must contain at least one error.</param>
    /// <returns>A 400 response carrying every issue.</returns>
    public static ActionResult InvalidWorkflow(this ControllerBase controller, ValidationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        foreach (var issue in result.Errors)
        {
            controller.ModelState.AddModelError(issue.StepId ?? issue.Code, $"{issue.Code}: {issue.Message}");
        }

        var problem = new ValidationProblemDetails(controller.ModelState)
        {
            Title = "The workflow is not valid.",
            Status = StatusCodes.Status400BadRequest
        };

        problem.Extensions["issues"] = result.Issues;

        return controller.ValidationProblem(problem);
    }
}
