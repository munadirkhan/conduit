using Conduit.Core.Cases;
using Conduit.Data;
using Conduit.Server.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Conduit.Server.Controllers;

/// <summary>
/// The matters work is performed under, and the acquisitions attached to each. Runs hang
/// off a case so that every generated command, exit code and hash can be traced back to
/// the matter it was performed under.
/// </summary>
[ApiController]
[Route("api/cases")]
[Produces("application/json")]
public sealed class CasesController(ConduitDbContext db) : ControllerBase
{
    /// <summary>Lists every case with its evidence sources, newest first.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>Every case.</returns>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CaseResponse>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<CaseResponse>>> List(CancellationToken cancellationToken)
    {
        var cases = await db.Cases
            .AsNoTracking()
            .Include(entity => entity.EvidenceSources)
            .OrderByDescending(entity => entity.CreatedAt)
            .ToListAsync(cancellationToken);

        return Ok(cases.Select(CaseResponse.From).ToList());
    }

    /// <summary>Returns one case with its evidence sources.</summary>
    /// <param name="id">The case id.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The case.</returns>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<CaseResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CaseResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var found = await db.Cases
            .AsNoTracking()
            .Include(entity => entity.EvidenceSources)
            .FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

        return found is null ? CaseNotFound(id) : Ok(CaseResponse.From(found));
    }

    /// <summary>
    /// Opens a case. The case number is the lab's primary human identifier, so a second
    /// case claiming one that already exists is rejected rather than silently merged.
    /// </summary>
    /// <param name="request">The case to open.</param>
    /// <param name="cancellationToken">Cancels the read and the write.</param>
    /// <returns>The new case.</returns>
    [HttpPost]
    [ProducesResponseType<CaseResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CaseResponse>> Create(
        [FromBody] CreateCaseRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.CaseNumber))
        {
            return this.InvalidField("caseNumber", "A case number is required.");
        }

        var caseNumber = request.CaseNumber.Trim();

        if (await db.Cases.AnyAsync(entity => entity.CaseNumber == caseNumber, cancellationToken))
        {
            return Problem(
                detail: $"Case '{caseNumber}' already exists.",
                statusCode: StatusCodes.Status409Conflict,
                title: "Case number taken.");
        }

        var created = new Case
        {
            CaseNumber = caseNumber,
            Description = request.Description,
            CreatedBy = User.Identity?.Name ?? string.Empty
        };

        db.Cases.Add(created);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = created.Id }, CaseResponse.From(created));
    }

    /// <summary>
    /// Attaches one acquisition to a case. Hashes are not supplied here: they are
    /// recorded by the workflow that reads the source, before and after any transfer.
    /// </summary>
    /// <param name="id">The case id.</param>
    /// <param name="request">The acquisition to attach.</param>
    /// <param name="cancellationToken">Cancels the read and the write.</param>
    /// <returns>The attached evidence source.</returns>
    [HttpPost("{id:guid}/evidence")]
    [ProducesResponseType<EvidenceSourceResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<EvidenceSourceResponse>> AddEvidence(
        Guid id,
        [FromBody] AddEvidenceRequest request,
        CancellationToken cancellationToken)
    {
        var errors = new List<FieldError>();

        if (string.IsNullOrWhiteSpace(request.EvidenceNumber))
        {
            errors.Add(new FieldError("evidenceNumber", "An evidence number is required."));
        }

        if (string.IsNullOrWhiteSpace(request.Path))
        {
            errors.Add(new FieldError("path", "A path to the image or collection is required."));
        }

        if (errors.Count > 0)
        {
            return this.InvalidFields(errors);
        }

        // Tracked: the case's evidence collection is about to be written to.
        var found = await db.Cases
            .Include(entity => entity.EvidenceSources)
            .FirstOrDefaultAsync(entity => entity.Id == id, cancellationToken);

        if (found is null)
        {
            return CaseNotFound(id);
        }

        var evidence = new EvidenceSource
        {
            CaseId = found.Id,
            EvidenceNumber = request.EvidenceNumber!.Trim(),
            Path = request.Path!,
            Format = request.Format
        };

        found.EvidenceSources.Add(evidence);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(
            nameof(Get),
            new { id = found.Id },
            EvidenceSourceResponse.From(evidence));
    }

    private ObjectResult CaseNotFound(Guid id) =>
        Problem(
            detail: $"No case with id '{id}' exists.",
            statusCode: StatusCodes.Status404NotFound,
            title: "Case not found.");
}
