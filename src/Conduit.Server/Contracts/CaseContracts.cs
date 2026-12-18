using Conduit.Core.Cases;

namespace Conduit.Server.Contracts;

/// <summary>A request to open a case.</summary>
public sealed record CreateCaseRequest
{
    /// <summary>
    /// Lab-assigned reference, e.g. "26-004182". Required and unique within the
    /// installation.
    /// </summary>
    public string? CaseNumber { get; init; }

    /// <summary>What the case concerns.</summary>
    public string Description { get; init; } = string.Empty;
}

/// <summary>A request to attach one acquisition to a case.</summary>
public sealed record AddEvidenceRequest
{
    /// <summary>Examiner-assigned exhibit reference within the case, e.g. "001A". Required.</summary>
    public string? EvidenceNumber { get; init; }

    /// <summary>Path to the image or collection as the node sees it. Required.</summary>
    public string? Path { get; init; }

    /// <summary>Container format the acquisition arrived in.</summary>
    public EvidenceFormat Format { get; init; } = EvidenceFormat.Unknown;
}

/// <summary>A case and the acquisitions attached to it.</summary>
/// <param name="Id">Case id.</param>
/// <param name="CaseNumber">Lab-assigned reference.</param>
/// <param name="Description">What the case concerns.</param>
/// <param name="Status">Where the case stands.</param>
/// <param name="CreatedBy">Who opened it, empty when unattributed.</param>
/// <param name="CreatedAt">When it was opened.</param>
/// <param name="EvidenceSources">Acquisitions attached to the case.</param>
public sealed record CaseResponse(
    Guid Id,
    string CaseNumber,
    string Description,
    CaseStatus Status,
    string CreatedBy,
    DateTimeOffset CreatedAt,
    IReadOnlyList<EvidenceSourceResponse> EvidenceSources)
{
    /// <summary>Projects a case and its evidence onto the response shape.</summary>
    /// <param name="case">The case to project.</param>
    /// <returns>The response.</returns>
    public static CaseResponse From(Case @case)
    {
        ArgumentNullException.ThrowIfNull(@case);

        return new CaseResponse(
            @case.Id,
            @case.CaseNumber,
            @case.Description,
            @case.Status,
            @case.CreatedBy,
            @case.CreatedAt,
            [.. @case.EvidenceSources
                .OrderBy(e => e.EvidenceNumber, StringComparer.OrdinalIgnoreCase)
                .Select(EvidenceSourceResponse.From)]);
    }
}

/// <summary>One acquisition attached to a case.</summary>
/// <param name="Id">Evidence source id.</param>
/// <param name="EvidenceNumber">Exhibit reference within the case.</param>
/// <param name="Path">Path to the image or collection as the node sees it.</param>
/// <param name="Format">Container format.</param>
/// <param name="SizeBytes">Size of the acquisition, zero when not yet measured.</param>
/// <param name="HashBeforeTransfer">SHA-256 recorded before any workflow moved the source.</param>
/// <param name="HashAfterTransfer">SHA-256 recomputed after the move completed.</param>
/// <param name="TransferVerified">
/// Null until both hashes exist; false means the transfer altered the data.
/// </param>
/// <param name="AddedAt">When the acquisition was attached.</param>
public sealed record EvidenceSourceResponse(
    Guid Id,
    string EvidenceNumber,
    string Path,
    EvidenceFormat Format,
    long SizeBytes,
    string? HashBeforeTransfer,
    string? HashAfterTransfer,
    bool? TransferVerified,
    DateTimeOffset AddedAt)
{
    /// <summary>Projects an acquisition onto the response shape.</summary>
    /// <param name="source">The acquisition to project.</param>
    /// <returns>The response.</returns>
    public static EvidenceSourceResponse From(EvidenceSource source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return new EvidenceSourceResponse(
            source.Id,
            source.EvidenceNumber,
            source.Path,
            source.Format,
            source.SizeBytes,
            source.HashBeforeTransfer,
            source.HashAfterTransfer,
            source.TransferVerified,
            source.AddedAt);
    }
}
